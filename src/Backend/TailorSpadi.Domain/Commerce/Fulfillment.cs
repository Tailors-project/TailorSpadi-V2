namespace TailorSpadi.Domain.Commerce;

public sealed record Handover(Guid Id, int[] Garments, DateTime AtUtc, string Status, decimal Fee,
    string? Address = null, string? Courier = null, string? Phone = null, string? Tracking = null,
    DateOnly? Expected = null, string? Collector = null, string? Failure = null, DateTime? ClosedAtUtc = null)
{
    public bool Away => Status is "Dispatched" or "Failed";
}

// The shop's choices and the agreed address belong to this order. An attempt
// keeps its own snapshot even when the next dispatch goes somewhere else.
public sealed class Fulfillment
{
    public bool Pickup { get; init; } = true;
    public bool Delivery { get; init; }
    public string Method { get; set; } = "Pickup";
    public string? Address { get; set; }
    public decimal? Fee { get; set; }
    public string? Approval { get; set; }
    public List<Handover> Attempts { get; init; } = [];

    public bool Away(int index) => Attempts.Any(row => row.Away && row.Garments.Contains(index));
    public bool CanDispatch => Method == "Delivery" && !string.IsNullOrWhiteSpace(Address)
        && Fee.HasValue && Approval is "Free" or "Approved" or "Agreed externally";

    public void ClearOffer(ShopOrder order)
    {
        Fee = null;
        Approval = null;
        UpdateTotal(order);
    }

    public void UpdateTotal(ShopOrder order)
    {
        decimal previous = order.DeliveryFee;
        order.DeliveryFee = order.Status == OrderStatus.Cancelled ? 0 :
            Attempts.Sum(row => row.Fee) + (CanDispatch ? Fee!.Value : 0);
        if (order.Status != OrderStatus.Cancelled)
        {
            order.Total += order.DeliveryFee - previous;
        }
    }

    public void Release(ShopOrder order, OrderChanges changes, Handover attempt)
    {
        Attempts.Add(attempt);
        if (attempt.Status == "Collected")
        {
            foreach (int index in attempt.Garments)
            {
                changes.Production[index] = OrderChanges.Delivered;
            }
        }

        ClearOffer(order);
    }
}
