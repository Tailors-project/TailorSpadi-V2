using Mediator;
using Microsoft.Extensions.Options;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Options;

namespace TailorSpadi.Api.Endpoints;

public static class CatalogEndpoints
{
    public sealed record DraftInput(int Version, StyleDetails Details);
    public sealed record RevisionInput(int Version);
    public sealed record FeaturedInput(int Version, int? FeaturedOrder);

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder catalog = endpoints.MapGroup("/api/catalog").WithTags("Catalog");
        catalog.MapGet("/styles", ([AsParameters] CatalogFilter filter, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListPublicStyles(filter), ct).AsTask());
        catalog.MapGet("/styles/{slug}", (string slug, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new GetPublicStyle(slug), ct).AsTask());
        catalog.MapGet("/categories", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListCategories(false), ct).AsTask());
        catalog.MapGet("/styles/{id:guid}/photos/{photoId:guid}", (Guid id, Guid photoId, HttpResponse response, IMediator mediator, CancellationToken ct) =>
            PhotoAsync(id, photoId, false, response, mediator, ct));

        RouteGroupBuilder manage = endpoints.MapGroup("/api/backoffice/catalog").WithTags("Catalog management")
            .RequireAuthorization(AuthPolicies.ManageBusiness);
        manage.MapGet("/styles", ([AsParameters] CatalogFilter filter, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListManagedStyles(filter), ct).AsTask());
        manage.MapGet("/styles/{id:guid}", (Guid id, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new GetManagedStyle(id), ct).AsTask());
        manage.MapPost("/styles", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new CreateStyle(), ct).AsTask());
        manage.MapPut("/styles/{id:guid}", (Guid id, DraftInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SaveStyle(id, input.Version, input.Details), ct).AsTask());
        manage.MapPut("/styles/{id:guid}/featured", (Guid id, FeaturedInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SetFeaturedOrder(id, input.Version, input.FeaturedOrder), ct).AsTask());
        MapPublication(manage, "publish", PublicationAction.Publish);
        MapPublication(manage, "unpublish", PublicationAction.Unpublish);
        MapPublication(manage, "discard", PublicationAction.Discard);
        manage.MapDelete("/styles/{id:guid}", async (Guid id, int version, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeleteStyle(id, version), ct);
            return Results.NoContent();
        });
        manage.MapPost("/styles/{id:guid}/photos", UploadAsync)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(OnboardingEndpoints.RequestSizeLimitBytes))
            .RequireRateLimiting(RateLimitPolicies.Upload);
        manage.MapGet("/styles/{id:guid}/photos/{photoId:guid}", (Guid id, Guid photoId, HttpResponse response, IMediator mediator, CancellationToken ct) =>
            PhotoAsync(id, photoId, true, response, mediator, ct));

        manage.MapGet("/categories", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListCategories(true), ct).AsTask());
        manage.MapPost("/categories", (CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SaveCategory(null, input), ct).AsTask());
        manage.MapPut("/categories/{id:guid}", (Guid id, CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SaveCategory(id, input), ct).AsTask());
        manage.MapDelete("/categories/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeleteCategory(id), ct);
            return Results.NoContent();
        });
        return endpoints;
    }

    private static void MapPublication(RouteGroupBuilder manage, string path, PublicationAction action)
    {
        manage.MapPost("/styles/{id:guid}/" + path, (Guid id, RevisionInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ChangePublication(id, input.Version, action), ct).AsTask());
    }

    private static async Task<ImageReceipt> UploadAsync(Guid id, HttpRequest request, IMediator mediator, IOptions<StorageOptions> storage, CancellationToken ct)
    {
        byte[] content = await LogoUpload.ReadAsync(request, storage.Value, ct)
            ?? throw ProblemException.BadRequest("invalid_image", "Choose an image within the upload size limit.");
        return await mediator.Send(new UploadStylePhoto(id, content), ct);
    }

    private static async Task<IResult> PhotoAsync(Guid id, Guid photoId, bool management, HttpResponse response, IMediator mediator, CancellationToken ct)
    {
        response.Headers.CacheControl = "no-store";
        byte[] content = await mediator.Send(new ReadStylePhoto(id, photoId, management), ct);
        return Results.Bytes(content, "image/webp");
    }
}
