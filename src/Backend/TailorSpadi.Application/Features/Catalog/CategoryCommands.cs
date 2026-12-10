using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record SaveCategory(Guid? Id, CategoryInput Input) : ICommand<CategoryDetails>;
public sealed record DeleteCategory(Guid Id) : ICommand<Unit>;

public sealed class CategoryCommands(IAppDbContext db, CatalogAccess access) :
    ICommandHandler<SaveCategory, CategoryDetails>, ICommandHandler<DeleteCategory, Unit>
{
    public async ValueTask<CategoryDetails> Handle(SaveCategory request, CancellationToken ct)
    {
        Guid shop = access.RequireManager();
        string name = request.Input.Name?.Trim() ?? "";
        if (name.Length is 0 or > 80 || name.Contains('\0') || request.Input.SortOrder < 0)
        {
            throw ProblemException.BadRequest("invalid_category", "Enter a category name up to 80 characters and a nonnegative position.");
        }

        CatalogCategory category;
        if (request.Id is { } id)
        {
            category = await FindAsync(shop, id, ct);
        }
        else
        {
            category = new CatalogCategory { TenantId = shop };
            db.CatalogCategories.Add(category);
        }

        category.Name = name;
        category.Active = request.Input.Active;
        category.SortOrder = request.Input.SortOrder;
        await access.SaveAsync(ct);
        return new(category.Id, category.Name, category.Active, category.SortOrder);
    }

    public async ValueTask<Unit> Handle(DeleteCategory request, CancellationToken ct)
    {
        Guid shop = access.RequireManager();
        CatalogCategory category = await FindAsync(shop, request.Id, ct);
        if (await db.CatalogStyles.AnyAsync(s => s.TenantId == shop
            && (s.DraftCategoryId == category.Id || s.PublishedCategoryId == category.Id), ct))
        {
            throw ProblemException.Conflict("category_in_use", "Move styles out of this category before deleting it.");
        }

        db.CatalogCategories.Remove(category);
        await access.SaveAsync(ct);
        return Unit.Value;
    }

    private async Task<CatalogCategory> FindAsync(Guid shop, Guid id, CancellationToken ct) =>
        await db.CatalogCategories.SingleOrDefaultAsync(c => c.TenantId == shop && c.Id == id, ct)
        ?? throw ProblemException.NotFound("category_missing", "Category not found.");
}
