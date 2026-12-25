namespace TailorSpadi.Domain.Commerce;

public sealed record OrderChange(Guid RequestId, Guid Actor, bool Management, DateTime AtUtc, string Action,
    int? Garment, string Reason, decimal Amount = 0, DateOnly? Date = null, DateOnly? PreviousDate = null,
    Guid? Proposal = null, decimal DiscountBasis = 0, MeasurementSnapshot? Previous = null, Guid? AlterationId = null, decimal? ReleasedWithBalance = null);

public sealed record MeasurementSnapshot(string Wearer, string Unit, string[] Required, Dictionary<string, decimal> Values, string? Guide);

public sealed record Alteration(Guid Id, int Garment, string Work, string[] Photos, string Status,
    DateOnly? Due = null, decimal Charge = 0, bool ExternalAgreement = false)
{
    public bool Active => Status is "Requested" or "Awaiting approval" or "In progress";
}

public sealed record DocumentRevision(string Kind, int? Garment, DateTime AtUtc, Guid Actor,
    bool Management, string Action, System.Text.Json.JsonElement Content, decimal Paid = 0, bool PaymentOnly = false);

public sealed class OrderChanges
{
    public List<DocumentRevision> Documents { get; init; } = [];
    public Dictionary<Guid, string> Covers { get; init; } = [];
    public List<string> DocumentPhotos { get; init; } = [];
    public List<OrderChange> Events { get; init; } = [];
    public HashSet<int> Cancelled { get; init; } = [];
    public HashSet<int> OnHold { get; init; } = [];
    public Dictionary<int, string> Instructions { get; init; } = [];

    public Fulfillment Fulfillment { get; set; } = new();

    public const string Ready = "Ready for collection";
    public const string Delivered = "Collected or delivered";
    public static IReadOnlyList<string> Stages { get; } =
        ["Awaiting production", "Cutting", "Sewing", "Fitting", "Finishing", "Quality check", Ready, Delivered];

    public Dictionary<int, string> Production { get; init; } = [];
    public List<Alteration> Alterations { get; init; } = [];
    public bool Urgent { get; set; }

    public string Stage(int index) => Production.GetValueOrDefault(index, Stages[0]);
    public bool Fulfilled(int index) => Stage(index) == Delivered;
    public bool Blocked(int index) => Cancelled.Contains(index) || OnHold.Contains(index) || Fulfilled(index) || Fulfillment.Away(index);

    public string Progress(int quantity)
    {
        var active = Enumerable.Range(0, quantity).Where(index => !Cancelled.Contains(index)).Select(Stage).Distinct().ToArray();
        return active.Length switch
        {
            0 => "Cancelled",
            1 => active[0] == Delivered ? "Fulfilled" : active[0],
            _ => active.Contains(Delivered) ? "Partially fulfilled" : "In production"
        };
    }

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
