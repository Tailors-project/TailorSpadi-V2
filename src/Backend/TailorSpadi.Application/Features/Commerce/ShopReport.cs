using System.Text.Json;
using System.Text.Json.Serialization;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record ShopReport(string? Period, DateOnly? From, DateOnly? To) : IQuery<ReportSummary>
{
    public (DateOnly From, DateOnly To) Dates(DateOnly today) => Period switch
    {
        "today" => (today, today),
        "week" => (today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), today),
        "month" or null => (new(today.Year, today.Month, 1), today),
        "year" => (new(today.Year, 1, 1), today),
        "custom" when From is { } from && To is { } to && from.Year > 1 && from <= to && to <= today => (from, to),
        _ => throw ProblemException.BadRequest("invalid_period", "Choose a report period ending on or before today.")
    };
}

public sealed record ReportPayments(decimal Received, decimal Outstanding, int CustomersOwing);
public sealed record ReportSummary(DateOnly From, DateOnly To, int OrderCount, decimal? OrderValue,
    decimal? Discounts, decimal? DeliveryCharges,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReportPayments? Payments);

public sealed class ShopReportHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time)
    : IQueryHandler<ShopReport, ReportSummary>
{
    public async ValueTask<ReportSummary> Handle(ShopReport request, CancellationToken ct)
    {
        Subscriptions.PlanUsage.Require(access.Plan, "Reports");
        Guid tenant = access.Require(ViewOperations, ViewFinancialReports);
        var today = DateOnly.FromDateTime(time.ToLocalTime(clock.GetUtcNow()).Date);
        var (from, to) = request.Dates(today);
        bool financial = access.Can(ViewFinancialReports);
        bool tracking = financial && await PaymentSettings.EnabledAsync(db, tenant, ct);
        var totals = new ReportTotals(from, to, time, tracking);
        var orders = db.Orders.AsNoTracking().Where(row => row.TenantId == tenant && row.DeclineReason == null
            && row.ReviewedAtUtc < totals.End && (tracking || row.ReviewedAtUtc >= totals.Start))
            .Select(row => new
            {
                Customer = row.WalkInId ?? row.UserId!.Value,
                Accepted = row.ReviewedAtUtc!.Value,
                row.ChangesJson,
                row.ItemsJson,
                Payments = tracking ? row.PaymentsJson : null
            });

        await foreach (var order in orders.AsAsyncEnumerable().WithCancellation(ct))
        {
            totals.Add(order.Customer, order.Accepted, order.ChangesJson, order.ItemsJson, order.Payments);
        }

        var result = totals.Summary();
        return financial ? result : result with { OrderValue = null, Discounts = null, DeliveryCharges = null };
    }
}

public sealed record ReportLine(decimal? Value, decimal Outstanding, decimal Deposits, PaymentEntry[] Receipts);

public sealed class ReportTotals(DateOnly from, DateOnly to, BusinessTime time, bool tracking)
{
    public DateTime Start { get; } = time.GetUtcDayBounds(from).Start;
    public DateTime End { get; } = time.GetUtcDayBounds(to).End;
    private readonly HashSet<Guid> _owing = [];
    private int _count;
    private decimal _value;
    private decimal _discounts;
    private decimal _delivery;
    private decimal _received;
    private decimal _outstanding;

    public ReportSummary Summary() => new(from, to, _count, _value, _discounts, _delivery,
        tracking ? new(_received, _outstanding, _owing.Count) : null);

    public ReportLine? Add(Guid customer, DateTime accepted, string changesJson, string itemsJson, string? paymentsJson)
    {
        if (accepted >= End)
        {
            return null;
        }

        var changes = JsonSerializer.Deserialize<OrderChanges>(changesJson)!;
        var confirmation = changes.Documents.LastOrDefault(row => row.Kind == "confirmation" && row.AtUtc < End);
        var prices = confirmation == null ? LegacyPrices(changes, itemsJson) :
            confirmation.Content.Deserialize<Prices>(JsonSerializerOptions.Web)!;
        decimal? value = accepted >= Start && !prices.Cancelled ? prices.Total : null;
        if (value != null)
        {
            _count++;
            _value += prices.Total;
            _discounts += prices.Discount;
            _delivery += prices.DeliveryFee;
        }

        if (!tracking)
        {
            return new(value, 0, 0, []);
        }

        // Corrections reverse and replace the receipt on its original day.
        var book = PaymentBook.Read(paymentsJson, changesJson);
        book.Entries.RemoveAll(row => row.ReceivedAtUtc >= End);
        var receipts = book.Entries.Where(row => row.ReceivedAtUtc >= Start).ToArray();
        _received += receipts.Sum(row => row.Amount);
        decimal deposits = 0;
        decimal paid = 0;
        var replaced = book.Entries.Where(row => row.Corrects.HasValue).Select(row => row.Corrects).ToHashSet();
        foreach (var receipt in book.Entries.Where(row => row.AlterationId == null && row.Amount > 0 && !replaced.Contains(row.Id))
                     .OrderBy(row => row.ReceivedAtUtc))
        {
            if (receipt.ReceivedAtUtc >= Start)
            {
                decimal requested = book.DepositLimits.GetValueOrDefault(receipt.Id, book.Deposit);
                deposits += Math.Clamp(requested - paid, 0, receipt.Amount);
            }
            paid += receipt.Amount;
        }
        decimal due = book.Balance(prices.Total).Outstanding;
        foreach (var alteration in changes.Alterations.Where(row => book.Alterations.ContainsKey(row.Id)))
        {
            string agreement = alteration.ExternalAgreement ? "Accept alteration" : "Approve alteration";
            if (changes.Events.Any(row => row.AlterationId == alteration.Id && row.Action == agreement && row.AtUtc < End))
            {
                due += book.Balance(prices.Total, alteration.Id).Outstanding;
            }
        }

        if (due > 0)
        {
            _owing.Add(customer);
            _outstanding += due;
        }
        return new(value, due, deposits, receipts);
    }

    private sealed record Prices(decimal Total, decimal Discount, decimal DeliveryFee, bool Cancelled);

    // Orders accepted before confirmation history began still have immutable lines and dated changes.
    private Prices LegacyPrices(OrderChanges changes, string itemsJson)
    {
        var prices = JsonSerializer.Deserialize<OrderLine[]>(itemsJson)!
            .SelectMany(line => Enumerable.Repeat(line.Price, line.Quantity)).ToArray();
        changes.Events.RemoveAll(row => row.AtUtc >= End);
        changes.Cancelled.Clear();
        foreach (var row in changes.Events.Where(row => row.Action is "Cancel" or "Approve cancellation"))
        {
            if (row.Garment is not int garment)
            {
                return new(0, 0, 0, true);
            }

            changes.Cancelled.Add(garment);
        }

        decimal subtotal = changes.Subtotal(prices);
        decimal discount = changes.DiscountFor(subtotal);
        return changes.Cancelled.Count == prices.Length ? new(0, 0, 0, true) :
            new(subtotal - discount + changes.Charges(), discount, 0, false);
    }
}
