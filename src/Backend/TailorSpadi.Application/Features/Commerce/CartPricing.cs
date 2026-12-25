using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

internal static class CartPricing
{
    public static async Task<Dictionary<Guid, PublicStyle>> StylesAsync(IAppDbContext db, Guid tenantId, Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0)
        {
            return [];
        }

        var rows = await db.CatalogStyles.AsNoTracking()
            .Where(style => style.TenantId == tenantId && ids.Contains(style.Id) && style.PublishedJson != null)
            .ToListAsync(ct);
        return rows.Select(PublicStyle.FromEntity).ToDictionary(style => style.Id);
    }

    public static bool Available(PublicStyle? style) => style is { Orderable: true, Details.Price: not null };

    public static void RequireAvailable(PublicStyle? style)
    {
        if (!Available(style))
        {
            throw ProblemException.Conflict("garment_unavailable", "This garment is currently unavailable.");
        }
    }

    public static Dictionary<string, string> ValidateOptions(Dictionary<string, string>? input, PublicStyle? style)
    {
        RequireAvailable(style);
        var options = input ?? [];
        // Older clients may still send selections. No selection is required to order a style.
        if (options.Any(pair => !style!.Details.Options.Any(group => group.Name == pair.Key
            && group.Values.Any(value => value.Name == pair.Value))))
        {
            throw ProblemException.BadRequest("invalid_option", "Unknown garment option.");
        }

        return options;
    }

    public static async Task<CartView> ViewAsync(IAppDbContext db, ShoppingCart? cart, Guid tenantId, Guid? owner, CancellationToken ct)
    {
        if (cart is null)
        {
            return new([], 0, 0, "NGN", 0);
        }

        var lines = new CartContents(cart).Lines.Where(line => !line.Removed).ToList();
        var styles = await StylesAsync(db, tenantId, lines.Select(line => line.StyleId).Distinct().ToArray(), ct);
        Guid[] profileIds = lines.Where(line => line.ProfileId.HasValue).Select(line => line.ProfileId!.Value).Distinct().ToArray();
        Dictionary<Guid, MeasurementProfile> profiles = [];
        if (owner.HasValue && profileIds.Length > 0)
        {
            profiles = await db.MeasurementProfiles.AsNoTracking()
                .Where(profile => profile.UserId == owner.Value && profileIds.Contains(profile.Id))
                .ToDictionaryAsync(profile => profile.Id, ct);
        }

        var items = new List<CartItemView>(lines.Count);
        foreach (var line in lines)
        {
            styles.TryGetValue(line.StyleId, out var style);
            profiles.TryGetValue(line.ProfileId.GetValueOrDefault(), out var profile);
            items.Add(Item(line, style, profile));
        }

        return new(items, items.Sum(item => item.Quantity),
            items.Where(item => item.IsAvailable && !item.PriceChanged).Sum(item => item.Quantity * item.AcceptedPrice), "NGN", cart.Revision);
    }

    private static CartItemView Item(CartLine line, PublicStyle? style, MeasurementProfile? profile)
    {
        string[] required = style?.Details.RequiredMeasurements ?? [];
        var values = profile is null || line.Defer ? [] : CommerceInput.ReadMeasurements(profile.ValuesJson);
        var selected = required.Where(values.ContainsKey).ToDictionary(field => field, field => values[field]);
        return new(line.Id, line.StyleId, style?.Details.Name ?? line.StyleName, style?.Slug ?? line.Slug, line.Options, line.Quantity,
            line.Instructions, profile?.Id, line.AcceptedPrice, style?.Details.Price,
            Available(style),
            style?.Details.Price is decimal price && price != line.AcceptedPrice,
            required, required.Where(field => !values.ContainsKey(field)).ToArray(), selected, line.Defer ? null : profile?.Unit, line.MergedLineIds ?? [], style?.Details.ProductionDays,
            profile?.Wearer, profile?.ConfirmedAtUtc, style?.Details.FabricProvider ?? "undecided",
            style?.Details.FabricPrice, style?.Details.MeasurementGuide, line.Defer, style?.Details.Photos.FirstOrDefault()?.Id);
    }
}
