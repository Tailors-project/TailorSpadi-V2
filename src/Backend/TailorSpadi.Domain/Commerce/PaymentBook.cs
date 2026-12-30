using System.Text.Json;

namespace TailorSpadi.Domain.Commerce;

public sealed record PaymentEntry(Guid Id, Guid RequestId, Guid Actor, Guid? AlterationId, decimal Amount,
    DateTime ReceivedAtUtc, DateTime RecordedAtUtc, string Method, string Note, string Reason, Guid? Corrects = null);

public sealed record PaymentBalance(decimal Total, decimal Paid, decimal Deposit)
{
    public decimal Outstanding => Math.Max(0, Total - Paid);
    public decimal Excess => Math.Max(0, Paid - Total);
    public decimal DepositRemaining => Math.Max(0, Deposit - Paid);
    public string Status => Outstanding == 0 ? "Fully paid" : Paid == 0 ? "Unpaid" : "Partially paid";
}

public sealed class PaymentBook
{
    public decimal Deposit { get; set; }
    public List<PaymentEntry> Entries { get; init; } = [];
    public Dictionary<Guid, decimal> Alterations { get; set; } = [];
    public Dictionary<Guid, decimal> DepositLimits { get; init; } = [];
    public Dictionary<Guid, decimal> DepositRequests { get; init; } = [];

    public static PaymentBook Read(ShopOrder order) => Read(order.PaymentsJson, order.ChangesJson);

    public static PaymentBook Read(string? json, string? legacy)
    {
        if (json != null)
        {
            var saved = JsonSerializer.Deserialize<PaymentBook>(json)!;
            // Older receipts have no snapshot. Preserve their last known request before it changes.
            foreach (var receipt in saved.Entries.Where(row => row.AlterationId == null))
            {
                saved.DepositLimits.TryAdd(receipt.Id, saved.Deposit);
            }
            return saved;
        }

        var book = new PaymentBook();
        if (legacy != null && legacy.Contains("\"Charge\"", StringComparison.Ordinal))
        {
            book.UpdateCharges(JsonSerializer.Deserialize<OrderChanges>(legacy)!);
        }

        return book;
    }

    public void UpdateCharges(OrderChanges changes)
    {
        Alterations = changes.Alterations.Where(row => row.Charge > 0 && row.Status is "In progress" or "Completed")
            .ToDictionary(row => row.Id, row => row.Charge);
    }

    public void Save(ShopOrder order)
    {
        Deposit = Math.Min(Deposit, order.Total);
        order.PaymentsJson = JsonSerializer.Serialize(this);
    }

    public PaymentBalance Balance(decimal orderTotal, Guid? alterationId = null)
    {
        decimal total = alterationId.HasValue ? Alterations[alterationId.Value] : orderTotal;
        return new(total, Entries.Where(row => row.AlterationId == alterationId).Sum(row => row.Amount),
            alterationId.HasValue ? 0 : Math.Min(Deposit, total));
    }

    public PaymentEntry? Correctable(Guid id, Guid? alterationId) =>
        Entries.Any(row => row.Corrects == id) ? null :
            Entries.SingleOrDefault(row => row.Id == id && row.AlterationId == alterationId && row.Amount > 0);

    public void Record(PaymentEntry entry, PaymentEntry? original)
    {
        if (original != null)
        {
            // A correction restates the original receipt day. The audit time remains today.
            Entries.Add(entry with { Id = Guid.NewGuid(), Amount = -original.Amount, Method = original.Method, Note = "" });
        }

        if (entry.AlterationId == null)
        {
            DepositLimits[entry.Id] = original == null ? Deposit : DepositLimits.GetValueOrDefault(original.Id, Deposit);
        }
        Entries.Add(entry);
    }
}
