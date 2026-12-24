namespace TailorSpadi.Application.Features.Commerce;

public sealed record CheckoutInput(Guid RequestId, long Revision, string ReviewToken, DateOnly? PreferredDate);
public sealed record WalkInOrderInput(Guid RequestId, Guid WalkInId, WalkInGarment[] Garments);
public sealed record WalkInGarment(string Name, decimal Price, DateOnly CompletionDate, string? Instructions,
    Guid? WearerId = null, string[]? RequiredMeasurements = null, string FabricProvider = "undecided",
    decimal? FabricPrice = null, bool Defer = false, string? MeasurementGuide = null);
public sealed record AcceptOrderInput(DateOnly[] CompletionDates, int Revision);
public sealed record DeclineOrderInput(string Reason, int Revision);

// Unit numbers follow the immutable checkout line order, including repeated garments.
public sealed record OrderLine(Guid? StyleId, string Name, int Quantity, decimal Price, int? ProductionDays,
    Dictionary<string, string> Options, string Instructions, string[] RequiredMeasurements,
    Dictionary<string, decimal> Measurements, string? Unit, string? Wearer = null, string FabricProvider = "undecided",
    decimal? FabricPrice = null, string? MeasurementGuide = null);

public sealed record OrderSummary(Guid Id, string Number, string CustomerName, string Status, int Quantity,
    decimal Total, string Currency, DateTime SubmittedAtUtc);
public sealed record GarmentView(string Number, int ItemIndex, DateOnly? CompletionDate, Preparation? Preparation);
public sealed record OrderEvent(string Status, DateTime AtUtc);
public sealed record OrderView(OrderSummary Order, string Phone, string Email, bool WalkIn, DateOnly? PreferredDate,
    OrderLine[] Items, List<GarmentView> Garments, List<OrderEvent> History, string? DeclineReason, int Revision);
