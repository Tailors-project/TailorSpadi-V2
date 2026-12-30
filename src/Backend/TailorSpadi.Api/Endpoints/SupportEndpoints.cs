using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Support;

namespace TailorSpadi.Api.Endpoints;

public static class SupportEndpoints
{
    public static void MapSupportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var owners = endpoints.MapGroup("/api/backoffice/support").RequireAuthorization(AuthPolicies.TenantBackoffice);
        var appeals = endpoints.MapGroup("/api/account/appeals").RequireAuthorization(AuthPolicies.PlatformUser);
        appeals.MapPost("/", (NewTicket input, SupportTickets tickets, CancellationToken ct) => tickets.Open(input, ct))
            .RequireRateLimiting(RateLimitPolicies.Upload);
        var admins = endpoints.MapGroup("/api/admin/support").RequireAuthorization(AuthPolicies.PlatformAdmin);
        var guests = endpoints.MapGroup("/api/support").RequireRateLimiting(RateLimitPolicies.PasswordReset);
        foreach (var group in new[] { owners, admins, guests, appeals })
        {
            group.WithTags("Support").AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            });
        }
        foreach (var group in new[] { owners, admins, appeals })
        {
            group.MapGet("/", (Guid? shop, SupportTickets tickets, CancellationToken ct) => tickets.List(shop, ct));
            group.MapGet("/{id:guid}", (Guid id, SupportTickets tickets, CancellationToken ct) => tickets.Read(id, ct));
            group.MapPost("/{id:guid}", (Guid id, TicketUpdate input, SupportTickets tickets, CancellationToken ct) =>
                tickets.Update(id, input, ct));
            group.MapGet("/access", (Guid? shop, SupportAccess access, CancellationToken ct) => access.History(shop, ct));
        }
        owners.MapPost("/", (NewTicket input, SupportTickets tickets, CancellationToken ct) => tickets.Open(input, ct))
            .RequireRateLimiting(RateLimitPolicies.Upload);
        owners.MapPost("/access/{id:guid}", async (Guid id, AccessDecision decision, SupportAccess access, CancellationToken ct) =>
        {
            await access.Decide(id, decision, ct);
            return Results.NoContent();
        });
        admins.MapPost("/access/{shop:guid}", async (Guid shop, AccessReason reason, SupportAccess access, CancellationToken ct) =>
        {
            await access.Request(shop, reason, ct);
            return Results.NoContent();
        });
        admins.MapPost("/access/{id:guid}/view", (Guid id, SupportLookup input, SupportAccess access, CancellationToken ct) =>
            access.View(id, input, ct));
        guests.MapPost("/", async (PublicRequest input, SupportTickets tickets, CancellationToken ct) =>
        {
            await tickets.SubmitPublic(input, ct);
            return Results.Accepted();
        });
        guests.MapPost("/verify", (PublicReply input, SupportTickets tickets, CancellationToken ct) =>
            tickets.PublicConversation(input, ct));
    }
}
