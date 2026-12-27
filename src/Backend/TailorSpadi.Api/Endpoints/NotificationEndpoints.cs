using Mediator;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Commerce;

namespace TailorSpadi.Api.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/notifications").RequireAuthorization(AuthPolicies.TenantUser);
        group.MapHub<NotificationHub>("/hub", options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.LongPolling.PollTimeout = TimeSpan.FromSeconds(45);
            options.CloseOnAuthenticationExpiration = true;
        });
        group.MapGet("", (int? page, HttpContext context, IMediator sender, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "private, no-store";
            return sender.Send(new GetInbox(page ?? 1), ct);
        });
        group.MapPost("/{id:guid}/read", (Guid id, ISender sender, CommerceAccess access,
            IHubContext<NotificationHub> hub, CancellationToken ct) => UpdateAsync(new MarkRead(id), sender, access, hub, ct));
        group.MapPost("/read-all", (ISender sender, CommerceAccess access,
            IHubContext<NotificationHub> hub, CancellationToken ct) => UpdateAsync(new MarkRead(null), sender, access, hub, ct));
        group.MapPut("/email", (SetOrderEmails input, ISender sender, CommerceAccess access,
            IHubContext<NotificationHub> hub, CancellationToken ct) => UpdateAsync(input, sender, access, hub, ct));
    }

    private static async Task<IResult> UpdateAsync(ICommand<bool> request, ISender sender, CommerceAccess access,
        IHubContext<NotificationHub> hub, CancellationToken ct)
    {
        if (await sender.Send(request, ct))
        {
            await hub.Clients.Group(NotificationHub.Group(access.TenantId, access.UserId)).SendAsync("InboxChanged", ct);
        }

        return Results.NoContent();
    }
}
