using TailorSpadi.Application.Features.Subscriptions;
using Mediator;
using Microsoft.Extensions.Options;
using TailorSpadi.Api.Contracts;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Identity;
using TailorSpadi.Application.Options;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Api.Endpoints;

/// <summary>Platform administrator sign-in: its own endpoints, audience, cookie and account type.</summary>
public static class AdminAuthEndpoints
{
    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/admin/auth").WithTags("Admin");

        group.MapPost("/login", async (
                LoginRequest request, HttpContext http, IMediator mediator, IOptions<AuthOptions> options, CancellationToken ct) =>
            {
                SessionResult result = await mediator.Send(
                    new AdminLoginCommand(request.Email ?? string.Empty, request.Password ?? string.Empty, SessionHttp.UserAgent(http)), ct);
                return SessionHttp.Respond(http, options.Value, result);
            })
            .RequireRateLimiting(RateLimitPolicies.Login);

        group.MapPost("/refresh", (HttpContext http, IMediator mediator, IOptions<AuthOptions> options, CancellationToken ct) =>
                AuthEndpoints.RefreshAsync(http, AuthScope.Admin, mediator, options.Value, ct))
            .AddEndpointFilter<CookieRequestGuard>()
            .RequireRateLimiting(RateLimitPolicies.Refresh);

        group.MapPost("/logout", (HttpContext http, IMediator mediator, IOptions<AuthOptions> options, CancellationToken ct) =>
                AuthEndpoints.LogoutAsync(http, AuthScope.Admin, mediator, options.Value, ct))
            .AddEndpointFilter<CookieRequestGuard>()
            .RequireRateLimiting(RateLimitPolicies.Refresh);

        // A protected probe the admin shell uses to confirm an admin session; tenant and platform tokens are refused.
        group.MapGet("/me", async (IMediator mediator, CancellationToken ct) =>
                Results.Ok(await mediator.Send(new GetMeQuery(), ct)))
            .RequireAuthorization(AuthPolicies.PlatformAdmin);

        group.MapPost("/accept", async (AcceptAdmin input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(input, ct))).RequireRateLimiting(RateLimitPolicies.Register);

        var admin = endpoints.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.PlatformAdmin);
        admin.MapGet("/subscriptions", (string? search, int? page, Billing billing, CancellationToken ct) =>
            billing.Directory(search, page, ct));
        admin.MapPut("/subscriptions/bank", (BankChange input, Billing billing, CancellationToken ct) =>
            billing.SaveBank(input, ct)).RequireAuthorization(AuthPolicies.SuperAdmin);
        admin.MapGet("/subscriptions/{id:guid}", (Guid id, Billing billing, CancellationToken ct) => billing.Read(id, ct));
        admin.MapGet("/subscriptions/proof/{id:guid}", (Guid id, Billing billing, CancellationToken ct) => billing.Proof(id, ct));
        admin.MapPost("/subscriptions/{id:guid}", (Guid id, BillingAction input, Billing billing, CancellationToken ct) =>
            billing.Change(id, input, ct));
        var owner = endpoints.MapGroup("/api/backoffice/subscription").RequireAuthorization(AuthPolicies.TenantBackoffice);
        owner.MapGet("/billing", (Billing billing, CancellationToken ct) => billing.Read(null, ct));
        owner.MapPost("/billing", (BillingAction input, Billing billing, CancellationToken ct) => billing.Change(null, input, ct))
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(OnboardingEndpoints.RequestSizeLimitBytes));
        admin.MapGet("/plans", (PlanManagement plans, CancellationToken ct) => plans.Read(ct));
        admin.MapPut("/plans", (PlanChange input, PlanManagement plans, CancellationToken ct) => plans.Change(input, ct));
        endpoints.MapGet("/api/backoffice/subscription", (PlanManagement plans, CancellationToken ct) => plans.Business(ct))
            .RequireAuthorization(AuthPolicies.TenantBackoffice);
        admin.MapGet("/overview", async (AdminDirectory directory, CancellationToken ct) =>
            Results.Ok(await directory.Overview(ct)));
        admin.MapGet("/businesses", async ([AsParameters] DirectoryFilter filter, AdminDirectory directory, CancellationToken ct) =>
            Results.Ok(await directory.Search(filter, ct)));
        admin.MapGet("/businesses/{id:guid}", async (Guid id, AdminDirectory directory, CancellationToken ct) =>
            Results.Ok(await directory.Profile(id, ct)));
        var accounts = admin.MapGroup("/accounts").RequireAuthorization(AuthPolicies.SuperAdmin);
        accounts.MapGet("/", async (AdminDirectory directory, CancellationToken ct) => Results.Ok(await directory.Accounts(ct)));
        accounts.MapPost("/", async (ManageAdmin input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(input, ct)));

        return endpoints;
    }
}
