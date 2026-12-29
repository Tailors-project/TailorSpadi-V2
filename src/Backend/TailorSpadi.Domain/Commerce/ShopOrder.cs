using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Commerce;

public enum OrderStatus { Pending, Accepted, Declined, Cancelled }

public sealed class ShopOrder : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public Guid? UserId { get; init; }
    public long PhotoBytes { get; set; }
    public Guid? WalkInId { get; init; }
    public Guid CreatedBy { get; init; }
    public Guid RequestId { get; init; }
    public string Number { get; init; } = "TP-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public string CustomerName { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Email { get; init; } = "";
    public string Currency { get; init; } = "NGN";
    public decimal Total { get; set; }
    public decimal DeliveryFee { get; set; }
    public string? FulfillmentEvent { get; set; }
    public int FulfillmentVersion { get; set; }
    public string? PaymentsJson { get; set; }
    public string? WorkJson { get; set; }
    public string ChangesJson { get; set; } = "{}";
    public int Quantity { get; init; }
    public DateOnly? PreferredDate { get; init; }
    public DateTime SubmittedAtUtc { get; init; }
    public string ItemsJson { get; init; } = "[]";
    public OrderStatus Status { get; private set; }
    public string PreparationJson { get; set; } = "{}";
    public int PreparationVersion { get; set; }
    public int Revision => (ReviewedAtUtc.HasValue ? 2 : 1) + PreparationVersion;
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? DeclineReason { get; private set; }
    public DateOnly[] CompletionDates { get; private set; } = [];

    public void Cancel()
    {
        Status = OrderStatus.Cancelled;
        Total = 0;
    }

    public bool TryReview(Guid actor, DateTime now, DateOnly today, DateOnly[] dates, string? declineReason)
    {
        if (Status != OrderStatus.Pending)
        {
            return false;
        }

        if (declineReason is null)
        {
            if (dates.Length != Quantity || dates.Any(date => date < today))
            {
                return false;
            }

            CompletionDates = dates;
            Status = OrderStatus.Accepted;
        }
        else
        {
            DeclineReason = declineReason;
            Status = OrderStatus.Declined;
        }

        ReviewedBy = actor;
        ReviewedAtUtc = now;
        return true;
    }
}
