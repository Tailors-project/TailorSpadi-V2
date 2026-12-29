using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record UploadStylePhoto(Guid StyleId, byte[] Content) : ICommand<ImageReceipt>;
public sealed record ReadStylePhoto(Guid StyleId, Guid PhotoId, bool Management) : IQuery<byte[]>;

public sealed class CatalogFiles(IAppDbContext db, CatalogAccess access, IFileStorage storage, IImageProcessor processor, TimeProvider clock)
    : ICommandHandler<UploadStylePhoto, ImageReceipt>, IQueryHandler<ReadStylePhoto, byte[]>
{
    public async ValueTask<ImageReceipt> Handle(UploadStylePhoto request, CancellationToken ct)
    {
        CatalogStyle style = await access.OwnedStyleAsync(request.StyleId, null, ct);
        int count = await db.CatalogImages.CountAsync(i => i.StyleId == style.Id, ct);
        // Allow replacements while the live and draft versions still reference old files.
        int linked = StyleDetails.Read(style.DraftJson).Photos.Length +
            (style.PublishedJson == null ? 0 : StyleDetails.Read(style.PublishedJson).Photos.Length);
        if (count >= linked + Math.Max(36L, access.PhotoLimit ?? 36))
        {
            throw ProblemException.BadRequest("photo_limit", "Finish saving your photos before uploading more.");
        }

        ProcessedImage processed;
        try
        {
            processed = processor.ProcessGarmentPhoto(request.Content);
        }
        catch (InvalidImageException exception)
        {
            throw ProblemException.BadRequest("invalid_image", exception.Message);
        }

        var image = new CatalogImage { Bytes = processed.Content.Length, StyleId = style.Id, TenantId = style.TenantId, CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
        await storage.SaveAsync(image.StorageKey, processed.Content, ct);
        try
        {
            db.CatalogImages.Add(image);
            await access.SaveAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(image.StorageKey, CancellationToken.None);
            throw;
        }

        return new(image.Id);
    }

    public async ValueTask<byte[]> Handle(ReadStylePhoto request, CancellationToken ct)
    {
        Guid shop = request.Management ? access.RequireManager() : await access.PublicShopAsync(ct);
        CatalogImage? image = await db.CatalogImages.AsNoTracking().SingleOrDefaultAsync(
            i => i.TenantId == shop && i.StyleId == request.StyleId && i.Id == request.PhotoId, ct);
        if (image is null)
        {
            throw CatalogAccess.StyleMissing();
        }

        if (!request.Management)
        {
            string? snapshot = await db.CatalogStyles.AsNoTracking().Where(s => s.Id == request.StyleId && s.TenantId == shop)
                .Select(s => s.PublishedJson).SingleOrDefaultAsync(ct);
            if (snapshot is null || !StyleDetails.Read(snapshot).Photos.Any(p => p.Id == image.Id))
            {
                throw CatalogAccess.StyleMissing();
            }
        }

        return await storage.ReadAsync(image.StorageKey, ct) ?? throw CatalogAccess.StyleMissing();
    }

    internal static Guid[] ReferencedPhotos(CatalogStyle style)
    {
        IEnumerable<StylePhoto> photos = StyleDetails.Read(style.DraftJson).Photos;
        if (style.PublishedJson is not null)
        {
            photos = photos.Concat(StyleDetails.Read(style.PublishedJson).Photos);
        }

        return photos.Select(p => p.Id).Distinct().ToArray();
    }

    public async Task DeleteObjectsAsync(IEnumerable<CatalogImage> images)
    {
        foreach (CatalogImage image in images)
        {
            await storage.DeleteAsync(image.StorageKey, CancellationToken.None);
        }
    }
}
