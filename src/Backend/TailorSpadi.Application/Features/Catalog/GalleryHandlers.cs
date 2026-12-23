using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Application.Features.Catalog;

public sealed record GalleryInput(string Name, string Alt, int Position);
public sealed record GallerySlide(Guid Id, string Name, string Alt, int Position, string Image);
public sealed record ListGallery : IQuery<GallerySlide[]>;
public sealed record UploadGalleryStyle(GalleryInput Input, byte[] Content) : ICommand<Guid>;
public sealed record EditGalleryStyle(Guid Id, GalleryInput Input) : ICommand<Guid>;
public sealed record RemoveGalleryStyle(Guid Id) : ICommand<Guid>;
public sealed record ReadGalleryImage(Guid Id) : IQuery<byte[]>;

public sealed class GalleryHandlers(IAppDbContext db, IFileStorage files, IImageProcessor processor)
    : IQueryHandler<ListGallery, GallerySlide[]>, ICommandHandler<UploadGalleryStyle, Guid>,
      ICommandHandler<EditGalleryStyle, Guid>, ICommandHandler<RemoveGalleryStyle, Guid>, IQueryHandler<ReadGalleryImage, byte[]>
{
    private static string Key(Guid id) => $"gallery/{id:N}.webp";

    public async ValueTask<GallerySlide[]> Handle(ListGallery request, CancellationToken ct)
    {
        var rows = await db.GalleryStyles.AsNoTracking().OrderBy(s => s.Position).ThenBy(s => s.Id).ToListAsync(ct);
        return rows.Select(s => new GallerySlide(s.Id, s.Name, s.Alt, s.Position, s.StarterFile is null
            ? $"/api/style-gallery/{s.Id}/image" : "/style-gallery/" + s.StarterFile)).ToArray();
    }

    public async ValueTask<Guid> Handle(UploadGalleryStyle request, CancellationToken ct)
    {
        var style = new GalleryStyle { Name = "", Alt = "" };
        Apply(style, request.Input);
        ProcessedImage image;
        try { image = processor.ProcessGarmentPhoto(request.Content); }
        catch (InvalidImageException error) { throw ProblemException.BadRequest("invalid_image", error.Message); }
        await files.SaveAsync(Key(style.Id), image.Content, ct);
        try
        {
            db.GalleryStyles.Add(style);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await files.DeleteAsync(Key(style.Id), CancellationToken.None);
            throw;
        }
        return style.Id;
    }

    public async ValueTask<Guid> Handle(EditGalleryStyle request, CancellationToken ct)
    {
        var style = await Find(request.Id, ct);
        Apply(style, request.Input);
        await db.SaveChangesAsync(ct);
        return style.Id;
    }

    public async ValueTask<Guid> Handle(RemoveGalleryStyle request, CancellationToken ct)
    {
        var style = await Find(request.Id, ct);
        db.GalleryStyles.Remove(style);
        await db.SaveChangesAsync(ct);
        if (style.StarterFile is null)
        {
            await files.DeleteAsync(Key(style.Id), CancellationToken.None);
        }
        return style.Id;
    }

    public async ValueTask<byte[]> Handle(ReadGalleryImage request, CancellationToken ct)
    {
        var style = await Find(request.Id, ct);
        if (style.StarterFile is not null)
        {
            throw Missing();
        }
        return await files.ReadAsync(Key(style.Id), ct) ?? throw Missing();
    }

    private async Task<GalleryStyle> Find(Guid id, CancellationToken ct) =>
        await db.GalleryStyles.SingleOrDefaultAsync(s => s.Id == id, ct) ?? throw Missing();

    private static ProblemException Missing() => ProblemException.NotFound("gallery_style_missing", "Style no longer available.");

    private static void Apply(GalleryStyle style, GalleryInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100 ||
            string.IsNullOrWhiteSpace(input.Alt) || input.Alt.Trim().Length > 300 || input.Position < 1)
        {
            throw ProblemException.BadRequest("invalid_gallery_style", "Enter a name, photo description and positive display position.");
        }
        style.Name = input.Name.Trim();
        style.Alt = input.Alt.Trim();
        style.Position = input.Position;
    }
}
