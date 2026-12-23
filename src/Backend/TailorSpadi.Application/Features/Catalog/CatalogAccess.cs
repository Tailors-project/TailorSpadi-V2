using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Catalog;

public sealed class CatalogAccess(IAppDbContext db, ITenantContext tenant, ICurrentUser caller)
{
    public Guid Shop => tenant.TenantId ?? throw ProblemException.NotFound("shop_required", "Open this page from a shop.");

    public Guid RequireManager()
    {
        Guid shop = Shop;
        if (caller.Scope != AuthScope.Tenant || caller.TenantId != shop || caller.Role is not { } role
            || !Permissions.Has(role, Permissions.ManageBusiness))
        {
            throw ProblemException.Forbidden("forbidden", "You cannot manage this catalog.");
        }

        return shop;
    }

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
