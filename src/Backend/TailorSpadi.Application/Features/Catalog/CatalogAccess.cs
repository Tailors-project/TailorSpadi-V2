using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Catalog;

public sealed class CatalogAccess(IAppDbContext db, ITenantContext tenant, CommerceAccess access, TimeProvider clock)
{
    public int? PhotoLimit => access.Plan is { } plan ? plan.Limits.Photos : 12;
    public Guid Shop => tenant.TenantId ?? throw ProblemException.NotFound("shop_required", "Open this page from a shop.");

    public async Task<Guid> PublicShopAsync(CancellationToken ct)
    {
        var plan = await Subscriptions.PlanUsage.Current(db, Shop, clock.GetUtcNow().UtcDateTime, ct);
        if (plan != null && (!plan.Has("Website") || !plan.Has("Catalog")))
        {
            throw ProblemException.NotFound("catalog_unavailable", "This catalog is unavailable.");
        }
        return Shop;
    }

    public Guid RequireManager() => access.Require(StaffPermission.ManageCatalog);

    public async Task<CatalogStyle> OwnedStyleAsync(Guid id, int? version, CancellationToken ct)
    {
        Guid shop = RequireManager();
        CatalogStyle style = await db.CatalogStyles.SingleOrDefaultAsync(s => s.TenantId == shop && s.Id == id, ct)
            ?? throw StyleMissing();
        if (version.HasValue && version != style.Version)
        {
            throw Changed();
        }

        return style;
    }

    public async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
        catch (DbUpdateException exception) when (db.IsUniqueViolation(exception))
        {
            throw ProblemException.Conflict("catalog_duplicate", "This name is already in use. Choose a different name.");
        }
        catch (DbUpdateException exception) when (db.IsForeignKeyViolation(exception))
        {
            throw ProblemException.Conflict("catalog_reference_changed", "Another catalog change affected this item. Reload and try again.");
        }
    }

    public static ProblemException StyleMissing() => ProblemException.NotFound("style_unavailable", "Style unavailable.");
    private static ProblemException Changed() => ProblemException.Conflict("style_changed", "This style changed. Reload the latest version before editing.");
}
