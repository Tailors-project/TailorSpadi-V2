using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record CheckoutInput(Guid RequestId, long Revision, string ReviewToken, DateOnly? PreferredDate, string Method = "Pickup", string? Address = null);
public sealed record WalkInOrderInput(Guid RequestId, Guid WalkInId, WalkInGarment[] Garments, string Method = "Pickup", string? Address = null);
public sealed record WalkInGarment(string Name, decimal Price, DateOnly CompletionDate, string? Instructions,
    Guid? WearerId = null, string[]? RequiredMeasurements = null, string FabricProvider = "undecided",
    decimal? FabricPrice = null, bool Defer = false, string? MeasurementGuide = null,
    int Quantity = 1, string[]? Photos = null, Dictionary<string, string>? Options = null);
public sealed record AcceptOrderInput(DateOnly[] CompletionDates, int Revision);
public sealed record DeclineOrderInput(string Reason, int Revision);

// Unit numbers follow the immutable checkout line order, including repeated garments.
public sealed record OrderLine(Guid? StyleId, string Name, int Quantity, decimal Price, int? ProductionDays,
    Dictionary<string, string> Options, string Instructions, string[] RequiredMeasurements,
    Dictionary<string, decimal> Measurements, string? Unit, string? Wearer = null, string FabricProvider = "undecided",
    decimal? FabricPrice = null, string? MeasurementGuide = null, string[]? Photos = null, string? QuoteNotes = null, Guid? CoverId = null);

public sealed record OrderSummary(Guid Id, string Number, string CustomerName, string Status, int Quantity,
    decimal Total, string Currency, DateTime SubmittedAtUtc, decimal DeliveryFee = 0);
public sealed record GarmentView(string Number, int ItemIndex, DateOnly? CompletionDate, Preparation? Preparation,
    bool Cancelled, bool OnHold, string? Instructions, string Stage, bool Started, bool Fulfilled);
public sealed record OrderEvent(string Status, DateTime AtUtc, string? By = null, int? Garment = null,
    string? Reason = null, decimal Amount = 0, DateOnly? Date = null, DateOnly? PreviousDate = null, Guid? OfferId = null, MeasurementSnapshot? Previous = null);
public sealed record OrderView(OrderSummary Order, string Phone, string Email, bool WalkIn, DateOnly? PreferredDate,
    OrderLine[] Items, List<GarmentView> Garments, List<OrderEvent> History, string? DeclineReason, int Revision,
    decimal Subtotal, decimal Discount, decimal Charges, Guid? WalkInId, string Progress, bool Urgent, List<Alteration> Alterations, Fulfillment Fulfillment,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PaymentView? Payments = null);
