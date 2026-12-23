using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Application.Features.Catalog;

namespace TailorSpadi.Application.Features.Categories;

public sealed record ListPlatformCategories : IQuery<CategoryDetails[]>;
public sealed record SavePlatformCategory(Guid? Id, CategoryInput Input) : ICommand<CategoryDetails>;
public sealed record DeletePlatformCategory(Guid Id) : ICommand<Unit>;

public sealed class PlatformCategoryCommands(IAppDbContext db, CatalogAccess access) :
    IQueryHandler<ListPlatformCategories, CategoryDetails[]>, ICommandHandler<SavePlatformCategory, CategoryDetails>,
    ICommandHandler<DeletePlatformCategory, Unit>
{
    public async ValueTask<CategoryDetails[]> Handle(ListPlatformCategories request, CancellationToken ct) =>
        await db.PlatformCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryDetails(c.Id, c.Name, c.Active, c.SortOrder, true)).ToArrayAsync(ct);

    public async ValueTask<CategoryDetails> Handle(SavePlatformCategory request, CancellationToken ct)
    {
        string name = request.Input.ValidatedName();
        PlatformCategory category;
        if (request.Id is { } id)
        {
            category = await FindAsync(id, ct);
        }
        else
        {
            category = new PlatformCategory();
            db.PlatformCategories.Add(category);
        }

        category.Name = name;
        category.Active = request.Input.Active;
        category.SortOrder = request.Input.SortOrder;
        await access.SaveAsync(ct);
        return new(category.Id, name, category.Active, category.SortOrder, true);
    }

    public async ValueTask<Unit> Handle(DeletePlatformCategory request, CancellationToken ct)
    {
        var category = await FindAsync(request.Id, ct);
        db.PlatformCategories.Remove(category);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (db.IsForeignKeyViolation(error))
        {
            throw ProblemException.Conflict("category_in_use", "A style uses this category. Deactivate it or move the style before deleting.");
        }

        return Unit.Value;
    }

    private async Task<PlatformCategory> FindAsync(Guid id, CancellationToken ct) =>
        await db.PlatformCategories.SingleOrDefaultAsync(c => c.Id == id, ct)
        ?? throw ProblemException.NotFound("category_missing", "Category not found.");
}
