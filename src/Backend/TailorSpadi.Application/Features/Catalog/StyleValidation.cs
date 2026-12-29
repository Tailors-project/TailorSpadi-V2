using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

internal static class StyleValidation
{
    public static async Task<bool> IsPlatformCategoryAsync(Guid? id, CatalogStyle style, IAppDbContext db, CancellationToken ct)
    {
        if (id is null || await db.CatalogCategories.AnyAsync(c => c.TenantId == style.TenantId && c.Id == id, ct))
        {
            return false;
        }

        if (await db.PlatformCategories.AnyAsync(c => c.Id == id && (c.Active || c.Id == style.DraftPlatformCategoryId), ct))
        {
            return true;
        }

        throw Error("categoryId", "Choose an available category from this shop.");
    }

    public static async Task<StyleDetails> ValidateAsync(StyleDetails? details, CatalogStyle style, IAppDbContext db,
        bool publishing, CancellationToken ct, int? photoLimit)
    {
        if (details is null)
        {
            throw Error("details", "Provide the style details.");
        }

        string name = details.Name?.Trim() ?? "";
        string description = details.Description?.Trim() ?? "";
        if (name.Length > 140 || description.Length > 4000 || name.Contains('\0') || description.Contains('\0'))
        {
            throw Error("name", "Keep the name within 140 characters and description within 4000.");
        }

        if (!ValidPrice(details.Price) || !ValidPrice(details.PreviousPrice) || details.Currency != "NGN")
        {
            throw Error("price", "Enter a valid NGN amount with up to two decimal places.");
        }

        if (publishing)
        {
            var missing = new List<ValidationFailure>();
            if (name.Length == 0)
            {
                missing.Add(new("name", "Enter a style name before publishing."));
            }

            if (details.Price is null or <= 0)
            {
                missing.Add(new("price", "Enter a price above zero before publishing."));
            }

            if (details.Options?.Any(group => group?.Values is not { Length: > 0 }) == true)
            {
                missing.Add(new("options", "Add at least one choice to each option group before publishing."));
            }

            if (missing.Count > 0)
            {
                throw new ValidationException(missing);
            }
        }

        if (details.ProductionDays is < 0 or > 3650)
        {
            throw Error("productionDays", "Choose a production time between 0 and 3650 days.");
        }

        StylePhoto[] photos = details.Photos ?? [];
        if (photos.Length > photoLimit && photos.Length > StyleDetails.Read(style.DraftJson).Photos.Length)
        {
            throw Error("photos", $"Choose up to {photoLimit} photos for this style.");
        }
        if (photos.Any(p => p is null || p.Id == Guid.Empty || p.Alt is null || p.Alt.Length > 250
            || p.CropX is < 0 or > 100 || p.CropY is < 0 or > 100))
        {
            throw Error("photos", "Use valid crop positions and short photo descriptions.");
        }

        Guid[] ids = photos.Select(p => p.Id).Distinct().ToArray();
        if (ids.Length != photos.Length || (ids.Length != 0 && ids.Length != await db.CatalogImages.CountAsync(
            p => p.TenantId == style.TenantId && p.StyleId == style.Id && ids.Contains(p.Id), ct)))
        {
            throw Error("photos", "Choose distinct photos uploaded for this style.");
        }

        StyleOption[] options = details.Options ?? [];
        if (options.Length > 8 || options.Any(g => g is null) || !ValidNames(options.Select(g => g.Name)))
        {
            throw Error("options", "Use up to eight option groups with unique names.");
        }

        foreach (StyleOption option in options)
        {
            if (option.Values is null || option.Values.Length > 40
                || option.Values.Any(v => v is null || (v.PhotoId is { } id && !ids.Contains(id)))
                || !ValidNames(option.Values.Select(v => v.Name)))
            {
                throw Error("options", "Choose valid, individually named options and photos. Published groups need at least one choice.");
            }
        }

        if (details.FabricProvider is not ("customer" or "tailor" or "undecided")
            || details.FabricPrice is { } fabric && (details.FabricProvider != "tailor" || !ValidPrice(fabric)
                || details.Price is null || fabric > details.Price))
        {
            throw Error("fabricPrice", "Choose a fabric provider and keep fabric cost within the total price.");
        }

        if (details.MeasurementGuide is { } guide && (guide.Length > 1000 || guide.Contains('\0')))
        {
            throw Error("measurementGuide", "Keep measurement instructions within 1000 characters.");
        }

        string[] required = details.RequiredMeasurements ?? [];
        if (required.Length > 32 || !ValidNames(required))
        {
            throw Error("requiredMeasurements", "Choose up to 32 uniquely named measurements.");
        }

        return details with
        {
            Name = name,
            Description = description,
            Photos = photos,
            Options = options.Select(o => new StyleOption(o.Name.Trim(), o.Values.Select(v => v with { Name = v.Name.Trim() }).ToArray())).ToArray(),
            RequiredMeasurements = required.Select(n => n.Trim()).ToArray()
        };
    }

    private static bool ValidPrice(decimal? price) => price is null || (price is >= 0 and < 1_000_000_000_000m
        && decimal.Round(price.Value, 2) == price);

    private static bool ValidNames(IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return names.All(n => !string.IsNullOrWhiteSpace(n) && n.Length <= 80 && !n.Contains('\0') && seen.Add(n.Trim()));
    }

    private static ValidationException Error(string field, string message) => new([new ValidationFailure(field, message)]);
}
