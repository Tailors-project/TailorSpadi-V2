using TailorSpadi.Application.Features.Tenants;
using TailorSpadi.Application.Features.Identity;
using TailorSpadi.Api.Security;

namespace TailorSpadi.Api.Endpoints;

public static class BusinessControlEndpoints
{
    public static void MapBusinessControls(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/admin").RequireAuthorization(AuthPolicies.PlatformAdmin);
        admin.MapGet("/audit", (AdminDirectory directory, string? search, string? category, int page, CancellationToken ct) =>
            directory.Audit(search, category, page, ct));
        admin.MapGet("/businesses/{id:guid}/controls", (Guid id, BusinessControls service, CancellationToken ct) =>
            service.Read(id, ct));
        admin.MapPost("/businesses/{id:guid}/controls", (Guid id, BusinessAction input, BusinessControls service, CancellationToken ct) =>
            service.Change(id, input, ct));

        var settings = admin.MapGroup("/settings").RequireAuthorization(AuthPolicies.SuperAdmin);
        settings.MapGet("/storage", (StorageReview review, CancellationToken ct) => review.StatusAsync(ct));
        settings.MapPost("/storage", async (StorageReview review, CancellationToken ct) =>
        {
            await review.CheckAsync(true, ct);
            return await review.StatusAsync(ct);
        });
        settings.MapGet("/", (PlatformManagement service, CancellationToken ct) => service.Read(ct));
        settings.MapPut("/", (SettingsChange input, PlatformManagement service, CancellationToken ct) =>
            service.Change(input, false, ct));
        settings.MapPost("/activate", (SettingsChange input, PlatformManagement service, CancellationToken ct) =>
            service.Change(input, true, ct));

        var owner = endpoints.MapGroup("/api/backoffice/settings").RequireAuthorization(AuthPolicies.TenantBackoffice);
        owner.MapGet("/", (BusinessControls service, CancellationToken ct) => service.Read(null, ct));
        owner.MapPost("/", (BusinessAction input, BusinessControls service, CancellationToken ct) => service.Change(null, input, ct));
        endpoints.MapGet("/api/account/restriction", (BusinessControls service, CancellationToken ct) => service.Restricted(ct))
            .RequireAuthorization(AuthPolicies.PlatformUser);
        endpoints.MapGet("/api/platform/settings", (PlatformPolicy policy) =>
        {
            var s = policy.Settings;
            return new { s.Name, s.Contact, s.Logo, s.Favicon, s.Country, s.Currency, s.TimeZone, s.Registration,
                s.UploadKb, s.Formats, s.SupportEmail, s.SupportPhone, s.Categories, s.Maintenance, s.Announcement, s.Terms, s.Privacy };
        });
    }
}
