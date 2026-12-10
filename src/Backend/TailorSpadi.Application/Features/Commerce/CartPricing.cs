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

    public static bool Available(PublicStyle style, Dictionary<string, string> options) =>
        style.Orderable && style.Details.Price.HasValue && style.Details.Options.Length == options.Count
        && style.Details.Options.All(group => options.TryGetValue(group.Name, out string? selected)
            && group.Values.Any(option => option.Name == selected && option.Available));

    public static Dictionary<string, string> ValidateOptions(Dictionary<string, string>? input, PublicStyle? style)
    {
        var options = input ?? [];
        if (style is null || !Available(style, options))
        {
            throw ProblemException.Conflict("garment_unavailable", "Select an available garment and its current options.");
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
        var values = profile is null ? [] : CommerceInput.ReadMeasurements(profile.ValuesJson);
        var selected = required.Where(values.ContainsKey).ToDictionary(field => field, field => values[field]);
        return new(line.Id, line.StyleId, style?.Details.Name ?? line.StyleName, style?.Slug ?? line.Slug, line.Options, line.Quantity,
            line.Instructions, profile?.Id, line.AcceptedPrice, style?.Details.Price,
            style is not null && Available(style, line.Options),
            style?.Details.Price is decimal price && price != line.AcceptedPrice,
            required, required.Where(field => !values.ContainsKey(field)).ToArray(), selected, profile?.Unit, line.MergedLineIds ?? []);
    }
}
