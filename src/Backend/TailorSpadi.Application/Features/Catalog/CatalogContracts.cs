using System.Text.Json;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record StylePhoto(Guid Id, string Alt, int CropX, int CropY);
public sealed record StyleOptionValue(string Name, bool Available, Guid? PhotoId);
public sealed record StyleOption(string Name, StyleOptionValue[] Values);

public sealed record StyleDetails(
    string Name, string Description, Guid? CategoryId, decimal? Price, decimal? PreviousPrice, string Currency,
    int? ProductionDays, bool Available, StylePhoto[] Photos, StyleOption[] Options, string[] RequiredMeasurements,
    string FabricProvider = "undecided", decimal? FabricPrice = null, string? MeasurementGuide = null)
{
    public static StyleDetails Empty => new("", "", null, null, null, "NGN", null, true, [], [], [], "customer");
    internal string ToSnapshot() => JsonSerializer.Serialize(this);
    internal static StyleDetails Read(string json) => JsonSerializer.Deserialize<StyleDetails>(json)!;
}

public sealed record PublicStyle(Guid Id, string Slug, DateTime PublishedAtUtc, int? FeaturedOrder, bool Orderable, StyleDetails Details)
{
    public static PublicStyle FromEntity(CatalogStyle style) => new(style.Id, style.Slug!, style.PublishedAtUtc!.Value,
        style.FeaturedOrder, style.Orderable, StyleDetails.Read(style.PublishedJson!));
}

public sealed record ManagedStyle(Guid Id, string? Slug, int Version, string Status, StyleDetails Draft,
    StyleDetails? Live, int? FeaturedOrder, DateTime? PublishedAtUtc)
{
    public int? PhotoLimit { get; init; }

    internal static ManagedStyle FromEntity(CatalogStyle style, int? photoLimit)
    {
        string status = style.PublishedJson is null ? "draft" : style.DraftJson == style.PublishedJson ? "published" : "pending";
        return new(style.Id, style.Slug, style.Version, status, StyleDetails.Read(style.DraftJson),
            style.PublishedJson is null ? null : StyleDetails.Read(style.PublishedJson), style.FeaturedOrder, style.PublishedAtUtc) { PhotoLimit = photoLimit };
    }
}

public sealed record CatalogPage<T>(T[] Items, int Total, int Page, int PageSize);
public sealed record ImageReceipt(Guid Id);
