using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Application.Features.Staff;

namespace TailorSpadi.Application.Features.Commerce;

public static class CommerceRegistration
{
    public static IServiceCollection AddCommerce(this IServiceCollection services) => services
        .AddScoped<CommerceAccess>()
        .AddScoped<StaffAccess>()
        .AddScoped<RoleManagement>()
        .AddScoped<CustomerService>()
        .AddScoped<CustomerDirectory>()
        .AddScoped<CartService>();
}

public sealed class CommerceAccess(ITenantContext tenant, ICurrentUser user)
{
    public Guid TenantId => tenant.TenantId
        ?? throw ProblemException.BadRequest("tenant_required", "Open a shop to continue.");

    public Guid? Shopper
    {
        get
        {
            Guid tenantId = TenantId;
            if (!user.IsAuthenticated)
            {
                return null;
            }

            if (user.Scope != AuthScope.Tenant || user.TenantId != tenantId || user.Id is null)
            {
                throw ProblemException.Forbidden("wrong_shop", "Sign in on this shop to continue.");
            }

            return user.Id;
        }
    }

    public Guid UserId => Shopper ?? throw ProblemException.Unauthorized("sign_in_required", "Sign in to continue.");

    public Guid RequireManager()
    {
        _ = UserId;
        if (user.Role is not { } role || !Permissions.Has(role, Permissions.ManageBusiness))
        {
            throw ProblemException.Forbidden("manage_customers_denied", "Business management access is required.");
        }

        return TenantId;
    }
}
