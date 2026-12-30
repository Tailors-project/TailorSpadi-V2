using TailorSpadi.Api.Errors;
using TailorSpadi.Application.Features.Tenants;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Tenancy;

namespace TailorSpadi.Api.Tenancy;

/// <summary>
/// Resolves the tenant from the accepted request host (never from forwarded host headers, query strings or
/// bodies) and fills the per-request tenant context. Unknown or unavailable tenants stop the request here.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantResolver resolver, TenantContext tenantContext)
    {
        if (context.Request.Path.StartsWithSegments("/health"))
        {
            await next(context);
            return;
        }

        TenantResolution result = await resolver.ResolveAsync(context.Request.Host.Value, context.RequestAborted);
        switch (result.Status)
        {
            case TenantResolutionStatus.Platform:
                break;
            case TenantResolutionStatus.Resolved:
                tenantContext.Set(result.Tenant);
                break;
            case TenantResolutionStatus.Suspended:
                await Reject(context, ProblemException.Forbidden("tenant_suspended", "This store is temporarily unavailable."));
                return;
            case TenantResolutionStatus.NotFound:
                await Reject(context, ProblemException.NotFound("tenant_not_found", "This store was not found."));
                return;
            default:
                await Reject(context, ProblemException.BadRequest("invalid_host", "The host name is not valid."));
                return;
        }

        var path = context.Request.Path;
        // Public metadata and unmatched routes must still work during a database outage.
        if (context.GetEndpoint() == null || path.StartsWithSegments("/api/system-info"))
        {
            await next(context);
            return;
        }
        var policy = context.RequestServices.GetRequiredService<PlatformPolicy>();
        await policy.Load(context.RequestServices.GetRequiredService<IAppDbContext>(), context.RequestAborted);
        if (!policy.Settings.Registration && (path.StartsWithSegments("/api/auth/register-tailor") ||
            path.StartsWithSegments("/api/onboarding") && !HttpMethods.IsGet(context.Request.Method)))
        {
            await Reject(context, ProblemException.Forbidden("registration_paused", "New business registration is paused."));
            return;
        }
        if (policy.Settings.Maintenance && !path.StartsWithSegments("/api/admin") && !path.StartsWithSegments("/api/platform/settings"))
        {
            await Reject(context, ProblemException.Forbidden("maintenance", "Maintenance is in progress. Please try again later."));
            return;
        }
        await next(context);
    }

    private static Task Reject(HttpContext context, ProblemException exception) =>
        ProblemFactory.Result(context, exception).ExecuteAsync(context);
}
