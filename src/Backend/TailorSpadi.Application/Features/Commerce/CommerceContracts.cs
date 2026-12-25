using System.Security.Cryptography;
using System.Text.Json;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record CustomerDetails(string FirstName, string LastName, string Phone, string Email);
public sealed record CustomerEdit(string FirstName, string LastName, string? Phone);
public sealed record AddressInput(string Label, string Line1, string City, string State, string Country = "Nigeria");
public sealed record AddressView(Guid Id, string Label, string Line1, string City, string State, string Country);
public sealed record MeasurementInput(string Name, string Unit, Dictionary<string, decimal> Values,
    string? Wearer = null, bool Confirm = false, DateTime? ExpectedConfirmation = null, bool ExpectUndated = false);
public sealed record MeasurementVersion(string Unit, Dictionary<string, decimal> Values, DateTime? ConfirmedAtUtc);
public sealed record MeasurementView(Guid Id, string Name, string Unit, Dictionary<string, decimal> Values,
    string? Wearer, DateTime? ConfirmedAtUtc, MeasurementVersion[] History);
public sealed record WalkInInput(string Name, string? Phone, string? Email, string Unit, Dictionary<string, decimal>? Measurements,
    bool Confirm = false, DateTime? ExpectedConfirmation = null, bool ExpectUndated = false);
public sealed record CustomerEntry(Guid Id, string Name, string Phone, string Email, string Kind, string? Unit, Dictionary<string, decimal> Measurements,
    MeasurementView[]? Wearers = null, DateTime? ConfirmedAtUtc = null, MeasurementVersion[]? History = null);
public sealed record AddCartItem(Guid StyleId, Dictionary<string, string>? Options, int Quantity, string? Instructions, Guid? ProfileId);
public sealed record UpdateCartItem(Dictionary<string, string>? Options, int Quantity, string? Instructions, Guid? ProfileId,
    decimal? AcceptPrice, long? ExpectedRevision = null, bool? Defer = null);
public sealed record CartItemView(
    Guid Id, Guid StyleId, string StyleName, string Slug, Dictionary<string, string> Options, int Quantity,
    string Instructions, Guid? ProfileId, decimal AcceptedPrice, decimal? CurrentPrice, bool IsAvailable,
    bool PriceChanged, string[] RequiredMeasurements, string[] MissingMeasurements, Dictionary<string, decimal> Measurements,
    string? Unit, Guid[] MergedLineIds, int? ProductionDays = null, string? Wearer = null, DateTime? ConfirmedAtUtc = null,
    string FabricProvider = "undecided", decimal? FabricPrice = null, string? MeasurementGuide = null, bool Defer = false, Guid? CoverId = null);
public sealed record CartView(List<CartItemView> Items, int Quantity, decimal Total, string Currency, long Revision)
{
    // Catalog and profile edits can change what will be shared without changing the cart revision.
    public string ReviewToken => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        Items.Where(item => item.IsAvailable && !item.PriceChanged))));
}
public sealed record CartRead(CartView Cart, bool RenewGuestCookie);
