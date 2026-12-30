using Mediator;
using TailorSpadi.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;

namespace TailorSpadi.Application.Features.Staff;

public sealed record StaffPhoto(Guid Id, bool Personal, byte[]? Upload, bool Remove = false) : ICommand<byte[]?>;

public sealed class StaffPhotoHandler(IAppDbContext db, CommerceAccess access, StaffAccess staff, ICurrentUser current,
    IFileStorage files, IImageProcessor images, TimeProvider clock) : ICommandHandler<StaffPhoto, byte[]?>
{
    public async ValueTask<byte[]?> Handle(StaffPhoto request, CancellationToken ct)
    {
        if (!request.Personal)
        {
            await staff.LoadAsync(ct);
            staff.Require(request.Upload == null && !request.Remove ? StaffPermission.ViewStaff : StaffPermission.EditStaff);
        }
        Guid scope = request.Personal ? StaffMemberships.PlatformUser(current) : access.TenantId;
        var job = await db.StaffEmployments.IgnoreQueryFilters().SingleOrDefaultAsync(row =>
            row.Id == request.Id && row.EndedAtUtc == null &&
            (request.Personal ? row.UserId == scope : row.TenantId == scope), ct);
        if (job == null || (request.Personal && !await db.TenantMemberships.IgnoreQueryFilters()
            .AnyAsync(row => row.UserId == scope && row.TenantId == job.TenantId && row.IsActive, ct)))
        {
            throw ProblemException.NotFound("not_found", "Staff profile not available.");
        }

        string key = job.PhotoKey ?? $"staff/{job.TenantId:N}/{job.Id:N}.png";
        if (request.Remove)
        {
            job.PhotoKey = null;
            job.PhotoBytes = 0;
            job.Revision = Guid.NewGuid();
            db.Audit(clock, "staff.photo-removed", current.Id, job.TenantId, job.StaffId, job.Id);
            await db.SaveChangesAsync(ct);
            await files.DeleteAsync(key, CancellationToken.None);
            return null;
        }
        if (request.Upload == null)
        {
            return await files.ReadAsync(key, ct);
        }

        string next = $"staff/{job.TenantId:N}/{job.Id:N}-{Guid.NewGuid():N}.png";
        try
        {
            var image = images.ProcessLogo(request.Upload);
            await files.SaveAsync(next, image.Content, ct);
            job.PhotoBytes = image.Content.LongLength;
            job.PhotoKey = next;
            job.Revision = Guid.NewGuid();
        }
        catch (InvalidImageException)
        {
            throw ProblemException.BadRequest("invalid_image", "Choose a valid PNG, JPEG or WebP photograph.");
        }

        db.Audit(clock, "staff.photo", current.Id, job.TenantId, job.StaffId, job.Id);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await files.DeleteAsync(next, CancellationToken.None);
            throw;
        }
        await files.DeleteAsync(key, CancellationToken.None);
        return null;
    }
}
