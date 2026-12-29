using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record LatestShopStyles : IQuery<DiscoveryStyle[]>;
public sealed record DiscoveryStyle(Guid Id, string Name, string Slug, string ShopName, string ShopUrl,
    decimal? Price, string Currency, StylePhoto? Cover);

public sealed class LatestShopStylesHandler(IAppDbContext db, ITenantContext tenant, IPublicUrlBuilder urls, TimeProvider clock) : IQueryHandler<LatestShopStyles, DiscoveryStyle[]>
{
    public async ValueTask<DiscoveryStyle[]> Handle(LatestShopStyles request, CancellationToken ct)
    {
        if (tenant.TenantId.HasValue)
        {
            throw ProblemException.NotFound("platform_required", "Open the platform homepage to discover styles.");
        }

        // The platform feed spans shops. Only project published snapshots from active storefronts.
        var rows = await (from style in db.CatalogStyles.IgnoreQueryFilters().AsNoTracking()
                          join shop in db.Tenants on style.TenantId equals shop.Id
                          where shop.Status == TenantStatus.Active && shop.Subdomain != null
                              && style.PublishedJson != null && style.Slug != null
                          orderby style.PublishedAtUtc descending, style.Id
                          select new { style.Id, style.Slug, style.PublishedJson, shop.BusinessName, shop.Subdomain,
                              shop.PlanSnapshotJson, shop.PlanEndsAtUtc })
            .Take(12).ToListAsync(ct);
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        return rows.Where(row =>
        {
            var plan = catalog?.Effective(row.PlanSnapshotJson, row.PlanEndsAtUtc, now);
            return plan == null || plan.Has("Website") && plan.Has("Catalog");
        }).Select(row =>
        {
            var details = StyleDetails.Read(row.PublishedJson!);
            return new DiscoveryStyle(row.Id, details.Name, row.Slug!, row.BusinessName, urls.Tenant(row.Subdomain!, "/"),
                details.Price, details.Currency, details.Photos.FirstOrDefault());
        }).ToArray();
    }
}
