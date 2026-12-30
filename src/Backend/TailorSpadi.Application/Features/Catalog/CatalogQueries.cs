using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record CatalogFilter(string? Search = null, Guid? CategoryId = null, bool? Available = null,
    string? Sort = null, int Page = 1, int PageSize = 24, string? Status = null);
public sealed record ListPublicStyles(CatalogFilter Filter) : IQuery<CatalogPage<PublicStyle>>;
public sealed record ListShopGallery : IQuery<PublicStyle[]>;
public sealed record ListManagedStyles(CatalogFilter Filter) : IQuery<CatalogPage<ManagedStyle>>;
public sealed record GetPublicStyle(string Slug) : IQuery<PublicStyle>;
public sealed record GetManagedStyle(Guid Id) : IQuery<ManagedStyle>;

public sealed class CatalogQueries(IAppDbContext db, CatalogAccess access) :
    IQueryHandler<ListPublicStyles, CatalogPage<PublicStyle>>,
    IQueryHandler<ListShopGallery, PublicStyle[]>,
    IQueryHandler<ListManagedStyles, CatalogPage<ManagedStyle>>,
    IQueryHandler<GetPublicStyle, PublicStyle>,
    IQueryHandler<GetManagedStyle, ManagedStyle>
{
    public async ValueTask<PublicStyle[]> Handle(ListShopGallery request, CancellationToken ct)
    {
        Guid shop = await access.PublicShopAsync(ct);
        var candidates = db.CatalogStyles.AsNoTracking()
            .Where(s => s.TenantId == shop && s.PublishedJson != null &&
                db.CatalogImages.Any(image => image.TenantId == shop && image.StyleId == s.Id))
            .OrderBy(s => s.FeaturedOrder == null).ThenBy(s => s.FeaturedOrder)
            .ThenByDescending(s => s.PublishedAtUtc).ThenBy(s => s.Id);
        var styles = new List<PublicStyle>(6);
        await foreach (var candidate in candidates.AsAsyncEnumerable().WithCancellation(ct))
        {
            // An image may belong only to the private draft. Count published photos only.
            var style = PublicStyle.FromEntity(candidate);
            if (style.Details.Photos.Length == 0)
            {
                continue;
            }

            styles.Add(style);
            if (styles.Count == 6)
            {
                break;
            }
        }
        return styles.ToArray();
    }

    public async ValueTask<CatalogPage<PublicStyle>> Handle(ListPublicStyles request, CancellationToken ct)
    {
        Guid shop = await access.PublicShopAsync(ct);
        CatalogFilter filter = request.Filter;
        IQueryable<CatalogStyle> query = db.CatalogStyles.AsNoTracking().Where(s => s.TenantId == shop && s.PublishedJson != null);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string search = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(s => s.PublishedName!.ToLower().Contains(search));
        }

        if (filter.CategoryId is { } category)
        {
            query = query.Where(s => s.PublishedCategoryId == category || s.PublishedPlatformCategoryId == category);
        }

        if (filter.Available == true)
        {
            query = query.Where(s => s.Orderable);
        }

        IOrderedQueryable<CatalogStyle> ordered = filter.Sort switch
        {
            "featured" => query.Where(s => s.FeaturedOrder != null).OrderBy(s => s.FeaturedOrder).ThenBy(s => s.PublishedName),
            "price-asc" => query.OrderBy(s => s.PublishedPrice),
            "price-desc" => query.OrderByDescending(s => s.PublishedPrice),
            "name" => query.OrderBy(s => s.PublishedName),
            _ => query.OrderByDescending(s => s.PublishedAtUtc)
        };
        return await PageAsync(ordered, filter, PublicStyle.FromEntity, ct);
    }

    public async ValueTask<CatalogPage<ManagedStyle>> Handle(ListManagedStyles request, CancellationToken ct)
    {
        Guid shop = access.RequireManager();
        CatalogFilter filter = request.Filter;
        IQueryable<CatalogStyle> query = db.CatalogStyles.AsNoTracking().Where(s => s.TenantId == shop);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string search = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(s => s.DraftName.ToLower().Contains(search));
        }

        query = filter.Status switch
        {
            "draft" => query.Where(s => s.PublishedJson == null),
            "published" => query.Where(s => s.PublishedJson != null && s.DraftJson == s.PublishedJson),
            "pending" => query.Where(s => s.PublishedJson != null && s.DraftJson != s.PublishedJson),
            _ => query
        };
        return await PageAsync(query.OrderByDescending(s => s.UpdatedAtUtc), filter, style => ManagedStyle.FromEntity(style, access.PhotoLimit), ct);
    }

    public async ValueTask<PublicStyle> Handle(GetPublicStyle request, CancellationToken ct)
    {
        Guid shop = await access.PublicShopAsync(ct);
        CatalogStyle? style = await db.CatalogStyles.AsNoTracking()
            .SingleOrDefaultAsync(s => s.TenantId == shop && s.Slug == request.Slug && s.PublishedJson != null, ct);
        return style is null ? throw CatalogAccess.StyleMissing() : PublicStyle.FromEntity(style);
    }

    public async ValueTask<ManagedStyle> Handle(GetManagedStyle request, CancellationToken ct) =>
        ManagedStyle.FromEntity(await access.OwnedStyleAsync(request.Id, null, ct), access.PhotoLimit);

    private static async Task<CatalogPage<T>> PageAsync<T>(IOrderedQueryable<CatalogStyle> query, CatalogFilter filter,
        Func<CatalogStyle, T> map, CancellationToken ct)
    {
        if (filter.Page < 1 || filter.PageSize is < 1 or > 100 || filter.Page > int.MaxValue / filter.PageSize)
        {
            throw ProblemException.BadRequest("invalid_page", "Choose a valid page and a page size between 1 and 100.");
        }

        int total = await query.CountAsync(ct);
        CatalogStyle[] rows = await query.ThenBy(s => s.Id).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArrayAsync(ct);
        return new(rows.Select(map).ToArray(), total, filter.Page, filter.PageSize);
    }
}
