using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record CreateStyle : ICommand<ManagedStyle>;
public sealed record SaveStyle(Guid Id, int Version, StyleDetails Details) : ICommand<ManagedStyle>;
public enum PublicationAction { Publish, Discard, Unpublish }
public sealed record ChangePublication(Guid Id, int Version, PublicationAction Action) : ICommand<ManagedStyle>;
public sealed record SetFeaturedOrder(Guid Id, int Version, int? FeaturedOrder) : ICommand<ManagedStyle>;
public sealed record DeleteStyle(Guid Id, int Version) : ICommand<Unit>;

public sealed class CatalogCommands(IAppDbContext db, CatalogAccess access, CatalogFiles files, TimeProvider clock) :
    ICommandHandler<CreateStyle, ManagedStyle>, ICommandHandler<SaveStyle, ManagedStyle>,
    ICommandHandler<ChangePublication, ManagedStyle>, ICommandHandler<SetFeaturedOrder, ManagedStyle>, ICommandHandler<DeleteStyle, Unit>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async ValueTask<ManagedStyle> Handle(CreateStyle request, CancellationToken ct)
    {
        var style = new CatalogStyle { TenantId = access.RequireManager() };
        style.SaveDraft(StyleDetails.Empty.ToSnapshot(), "", null, Now);
        db.CatalogStyles.Add(style);
        await access.SaveAsync(ct);
        return ManagedStyle.FromEntity(style, access.PhotoLimit);
    }

    public async ValueTask<ManagedStyle> Handle(SaveStyle request, CancellationToken ct)
    {
        CatalogStyle style = await access.OwnedStyleAsync(request.Id, request.Version, ct);
        Guid[] before = CatalogFiles.ReferencedPhotos(style);
        StyleDetails details = await StyleValidation.ValidateAsync(request.Details, style, db, false, ct, access.PhotoLimit);
        bool shared = await StyleValidation.IsPlatformCategoryAsync(details.CategoryId, style, db, ct);
        await MeasurementSettings.RememberAsync(db, style.TenantId, details.RequiredMeasurements, Now, ct);
        style.SaveDraft(details.ToSnapshot(), details.Name, shared ? null : details.CategoryId, Now, shared ? details.CategoryId : null);
        return await SaveAndCleanAsync(style, before, ct);
    }

    public async ValueTask<ManagedStyle> Handle(ChangePublication request, CancellationToken ct)
    {
        CatalogStyle style = await access.OwnedStyleAsync(request.Id, request.Version, ct);
        Guid[] before = CatalogFiles.ReferencedPhotos(style);
        if (request.Action == PublicationAction.Publish)
        {
            StyleDetails details = await StyleValidation.ValidateAsync(StyleDetails.Read(style.DraftJson), style, db, true, ct, access.PhotoLimit);
            string slug = style.Slug ?? await AllocateSlugAsync(style, details.Name, ct);
            style.Publish(slug, details.Price!.Value, details.Available, Now);
        }
        else
        {
            if (style.PublishedJson is null)
            {
                throw ProblemException.Conflict("style_not_published", "This style has no published version.");
            }

            if (request.Action == PublicationAction.Discard)
            {
                style.DiscardDraft(Now);
            }
            else
            {
                style.Unpublish(Now);
            }
        }

        return await SaveAndCleanAsync(style, before, ct);
    }

    public async ValueTask<ManagedStyle> Handle(SetFeaturedOrder request, CancellationToken ct)
    {
        CatalogStyle style = await access.OwnedStyleAsync(request.Id, request.Version, ct);
        if (request.FeaturedOrder is < 0)
        {
            throw ProblemException.BadRequest("invalid_position", "Use a nonnegative featured position.");
        }

        style.SetFeaturedOrder(request.FeaturedOrder, Now);
        await access.SaveAsync(ct);
        return ManagedStyle.FromEntity(style, access.PhotoLimit);
    }

    public async ValueTask<Unit> Handle(DeleteStyle request, CancellationToken ct)
    {
        CatalogStyle style = await access.OwnedStyleAsync(request.Id, request.Version, ct);
        CatalogImage[] images = await db.CatalogImages.Where(p => p.StyleId == style.Id).ToArrayAsync(ct);
        // A concurrent upload must cause deletion to retry with its storage key included.
        db.CatalogImages.RemoveRange(images);
        db.CatalogStyles.Remove(style);
        await access.SaveAsync(ct);
        await files.DeleteObjectsAsync(images);
        return Unit.Value;
    }

    private async Task<ManagedStyle> SaveAndCleanAsync(CatalogStyle style, Guid[] previousPhotos, CancellationToken ct)
    {
        // Retire removed photos and expired staged uploads in the same version-checked save as the snapshots.
        Guid[] retained = CatalogFiles.ReferencedPhotos(style);
        DateTime expiry = Now.AddDays(-1);
        CatalogImage[] removed = await db.CatalogImages.Where(p => p.StyleId == style.Id && !retained.Contains(p.Id)
            && (previousPhotos.Contains(p.Id) || p.CreatedAtUtc < expiry)).ToArrayAsync(ct);
        db.CatalogImages.RemoveRange(removed);
        await access.SaveAsync(ct);
        await files.DeleteObjectsAsync(removed);
        return ManagedStyle.FromEntity(style, access.PhotoLimit);
    }

    private async Task<string> AllocateSlugAsync(CatalogStyle style, string name, CancellationToken ct)
    {
        string slug = SubdomainRules.CreateBase(name);
        if (slug.Length == 0)
        {
            return $"style-{style.Id:N}";
        }

        if (await db.CatalogStyles.AnyAsync(s => s.TenantId == style.TenantId && s.Slug == slug, ct))
        {
            return $"{slug}-{style.Id:N}";
        }

        return slug;
    }
}
