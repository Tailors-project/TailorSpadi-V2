using Mediator;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using TailorSpadi.Application.Options;
using TailorSpadi.Application.Common;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Staff;

namespace TailorSpadi.Api.Endpoints;

public static class StaffEndpoints
{
    public static void MapStaffEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var staff = endpoints.MapGroup("/api/backoffice/staff").WithTags("Staff")
            .RequireAuthorization(AuthPolicies.TenantBackoffice);
        staff.MapGet("/access", async (RoleManagement roles, CancellationToken ct) =>
            Results.Ok(await roles.ReadAsync(ct)));
        staff.MapPost("/access", async (AccessChange change, RoleManagement roles, IHubContext<NotificationHub> hub, CancellationToken ct) =>
        {
            var result = await roles.ChangeAsync(change, ct);
            if (result is not SavedAccess saved)
            {
                return Results.Ok(result);
            }

            // Only signal a refresh. Each employee must reload through the protected endpoint.
            if (saved.Recipients.Length > 0)
            {
                var groups = saved.Recipients.Select(id => NotificationHub.Group(saved.TenantId, id)).ToArray();
                await hub.Clients.Groups(groups).SendAsync("AccessChanged", ct);
            }
            return Results.Ok(new { saved = true });
        });
        staff.MapGet("/training", async (LearnerManagement learners, CancellationToken ct) =>
            Results.Ok(await learners.ReadAsync(ct)));
        staff.MapPost("/training/{id:guid}", async (Guid id, TrainingChange input, LearnerManagement learners, CancellationToken ct) =>
            Results.Ok(new { deliveryFailed = !await learners.ChangeAsync(id, input, ct) }));
        MapPhoto(staff, false);
        staff.MapGet("/", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetStaff(), ct)));
        staff.MapPost("/invitations", async (InviteInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ManageInvitation(null, "invite", input), ct)));
        staff.MapPut("/invitations/{id:guid}", async (Guid id, InviteInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ManageInvitation(id, "edit", input), ct)));
        staff.MapPost("/invitations/{id:guid}/{action}", async (Guid id, string action, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ManageInvitation(id, action), ct)));
        staff.MapPost("/{id:guid}/{action}", async (Guid id, string action, StaffEdit input, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new ChangeStaff(id, action, input, false), ct);
            return Results.NoContent();
        });

        var personal = endpoints.MapGroup("/api/staff").WithTags("Personal membership")
            .RequireAuthorization(AuthPolicies.PlatformUser);
        personal.MapPost("/membership/{id:guid}/offer/{decision}", async (Guid id, string decision, LearnerManagement learners, CancellationToken ct) =>
        {
            await learners.RespondAsync(id, decision, ct);
            return Results.NoContent();
        });
        MapPhoto(personal, true);
        personal.MapGet("/membership", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(new { membership = await mediator.Send(new MyMembership(), ct) }));
        personal.MapPost("/invitations/respond", async (RespondToInvitation request, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(request, ct))).RequireRateLimiting(RateLimitPolicies.Login);
        personal.MapPost("/membership/{id:guid}/{action}", async (Guid id, string action, StaffEdit input, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new ChangeStaff(id, action, input, true), ct);
            return Results.NoContent();
        }).RequireRateLimiting(RateLimitPolicies.Login);
    }

    private static void MapPhoto(RouteGroupBuilder group, bool personal)
    {
        string path = (personal ? "/membership" : "") + "/{id:guid}/photo";
        group.MapGet(path, async (Guid id, HttpResponse response, IMediator mediator, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "private, no-store";
            var image = await mediator.Send(new StaffPhoto(id, personal, null), ct);
            return image == null ? Results.NoContent() : Results.Bytes(image, "image/png");
        });
        group.MapDelete(path, async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new StaffPhoto(id, personal, null, true), ct);
            return Results.NoContent();
        });
        group.MapPost(path, async (Guid id, HttpRequest request, IOptions<StorageOptions> storage, IMediator mediator, CancellationToken ct) =>
        {
            var content = await LogoUpload.ReadAsync(request, storage.Value, ct)
                ?? throw ProblemException.BadRequest("invalid_image", "Choose an image file.");
            await mediator.Send(new StaffPhoto(id, personal, content), ct);
            return Results.NoContent();
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(OnboardingEndpoints.RequestSizeLimitBytes))
            .RequireRateLimiting(RateLimitPolicies.Upload);
    }
}
