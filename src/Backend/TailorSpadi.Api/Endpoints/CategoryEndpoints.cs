using Mediator;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Categories;

namespace TailorSpadi.Api.Endpoints;

public static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/catalog/categories", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListCategories(false), ct).AsTask()).WithTags("Categories");

        var manage = endpoints.MapGroup("/api/backoffice/catalog/categories").WithTags("Shop categories")
            .RequireAuthorization(AuthPolicies.TenantBackoffice);
        manage.MapGet("/", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListCategories(true), ct).AsTask());
        manage.MapPost("/", (CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SaveCategory(null, input), ct).AsTask());
        manage.MapPut("/{id:guid}", (Guid id, CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SaveCategory(id, input), ct).AsTask());
        manage.MapDelete("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeleteCategory(id), ct);
            return Results.NoContent();
        });
        var platform = endpoints.MapGroup("/api/admin/catalog/categories").WithTags("Platform categories")
            .RequireAuthorization(AuthPolicies.PlatformAdmin);
        platform.MapGet("/", (IMediator mediator, CancellationToken ct) =>
            mediator.Send(new ListPlatformCategories(), ct).AsTask());
        platform.MapPost("/", (CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SavePlatformCategory(null, input), ct).AsTask());
        platform.MapPut("/{id:guid}", (Guid id, CategoryInput input, IMediator mediator, CancellationToken ct) =>
            mediator.Send(new SavePlatformCategory(id, input), ct).AsTask());
        platform.MapDelete("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeletePlatformCategory(id), ct);
            return Results.NoContent();
        });
        return endpoints;
    }
}
