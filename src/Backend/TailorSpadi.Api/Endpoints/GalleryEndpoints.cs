using Mediator;
using Microsoft.Extensions.Options;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Options;

namespace TailorSpadi.Api.Endpoints;

public static class GalleryEndpoints
{
    public static void MapGalleryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/style-gallery", async (HttpResponse response, IMediator mediator, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            return await mediator.Send(new ListGallery(), ct);
        });
        endpoints.MapGet("/api/style-gallery/{id:guid}/image", async (Guid id, IMediator mediator, CancellationToken ct) =>
            Results.Bytes(await mediator.Send(new ReadGalleryImage(id), ct), "image/webp"));

        var admin = endpoints.MapGroup("/api/admin/style-gallery").RequireAuthorization(AuthPolicies.PlatformAdmin);
        admin.MapPost("/", async (HttpRequest request, IMediator mediator, IOptions<StorageOptions> storage, CancellationToken ct) =>
        {
            byte[] bytes = await LogoUpload.ReadAsync(request, storage.Value, ct)
                ?? throw ProblemException.BadRequest("invalid_image", "Choose a photo within the upload limit.");
            var form = await request.ReadFormAsync(ct);
            int.TryParse(form["position"], out int position);
            var input = new GalleryInput(form["name"].ToString(), form["alt"].ToString(), position);
            return Results.Ok(await mediator.Send(new UploadGalleryStyle(input, bytes), ct));
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(OnboardingEndpoints.RequestSizeLimitBytes))
          .RequireRateLimiting(RateLimitPolicies.Upload);
        admin.MapPut("/{id:guid}", (Guid id, GalleryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new EditGalleryStyle(id, input), ct).AsTask());
        admin.MapDelete("/{id:guid}", (Guid id, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new RemoveGalleryStyle(id), ct).AsTask());
    }
}
