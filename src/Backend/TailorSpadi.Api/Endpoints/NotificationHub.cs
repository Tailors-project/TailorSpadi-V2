using Microsoft.AspNetCore.SignalR;
using TailorSpadi.Infrastructure.Security;

namespace TailorSpadi.Api.Endpoints;

public sealed class NotificationHub : Hub
{
    internal static string Dashboard(Guid tenant) => $"dashboard/{tenant:N}";
    internal static string Group(Guid tenant, Guid user) => $"{tenant:N}/{user:N}";

    // No client-callable subscription method. Both identifiers come from the validated token.
    public override async Task OnConnectedAsync()
    {
        var tenant = Guid.Parse(Context.User!.FindFirst(TokenService.TenantClaim)!.Value);
        var user = Guid.Parse(Context.User.FindFirst("sub")!.Value);
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(tenant, user), Context.ConnectionAborted);
        if (Context.User.FindFirst(TokenService.RoleClaim)?.Value is "TenantOwner" or "TenantStaff")
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Dashboard(tenant), Context.ConnectionAborted);
        }
        await base.OnConnectedAsync();
    }
}
