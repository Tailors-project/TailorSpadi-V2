using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Features.Catalog;

namespace TailorSpadi.Application.Features.Categories;

public sealed record ListCategories(bool Management) : IQuery<CategoryDetails[]>;

public sealed class CategoryQueries(IAppDbContext db, CatalogAccess access) : IQueryHandler<ListCategories, CategoryDetails[]>
{
    public async ValueTask<CategoryDetails[]> Handle(ListCategories request, CancellationToken ct)
    {
        Guid shop = request.Management ? access.RequireManager() : access.Shop;
        var local = await db.CatalogCategories.AsNoTracking().Where(c => c.TenantId == shop && (request.Management || c.Active))
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryDetails(c.Id, c.Name, c.Active, c.SortOrder, false)).ToArrayAsync(ct);
        var shared = await db.PlatformCategories.AsNoTracking().Where(c => request.Management || c.Active)
            .Select(c => new CategoryDetails(c.Id, c.Name, c.Active, c.SortOrder, true)).ToArrayAsync(ct);
        return local.Concat(shared).OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToArray();
    }
}
