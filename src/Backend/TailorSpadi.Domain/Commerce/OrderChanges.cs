namespace TailorSpadi.Domain.Commerce;

public sealed record OrderChange(Guid RequestId, Guid Actor, bool Management, DateTime AtUtc, string Action,
    int? Garment, string Reason, decimal Amount = 0, DateOnly? Date = null, DateOnly? PreviousDate = null,
    Guid? Proposal = null, decimal DiscountBasis = 0);

public sealed class OrderChanges
{
    public List<OrderChange> Events { get; init; } = [];
    public HashSet<int> Cancelled { get; init; } = [];
    public HashSet<int> OnHold { get; init; } = [];
    public Dictionary<int, string> Instructions { get; init; } = [];

    public bool Blocked(int index) => Cancelled.Contains(index) || OnHold.Contains(index);

    public IEnumerable<OrderChange> PendingOffers()
    {
        var decided = Events.Where(row => row.Proposal.HasValue).Select(row => row.Proposal).ToHashSet();
        return Events.Where(row => (row.Action is "Propose charge" or "Propose instructions") && !decided.Contains(row.RequestId));
    }

    public decimal Charges() => Events.Where(row => row.Action is "Approve charge" or "Add charge").Sum(row => row.Amount);

    public decimal Subtotal(decimal[] prices) => prices.Where((_, index) => !Cancelled.Contains(index)).Sum();

    // Always prorate from the original agreement to avoid accumulating rounding errors.
    public decimal DiscountFor(decimal subtotal)
    {
        var discount = Events.LastOrDefault(row => row.Action is "Discount" or "Percentage discount");
        if (discount is null || subtotal == 0)
        {
            return 0;
        }

        decimal basis = discount.Action == "Percentage discount" ? 100 : discount.DiscountBasis;
        if (basis <= 0)
        {
            return 0;
        }

        // Multiply first to keep half-kobo ties exact. Scale very large bulk orders before multiplying.
        decimal value = subtotal > 10_000_000_000_000_000m
            ? subtotal / basis * discount.Amount
            : subtotal * discount.Amount / basis;
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
