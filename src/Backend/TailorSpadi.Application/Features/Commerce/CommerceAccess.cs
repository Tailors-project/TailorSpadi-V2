using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Application.Security;

namespace TailorSpadi.Application.Features.Commerce;

public static class CommerceRegistration
{
    public static IServiceCollection AddCommerce(this IServiceCollection services) => services
        .AddScoped<CommerceAccess>()
        .AddScoped<StaffAccess>()
        .AddScoped<WorkBoard>()
        .AddScoped<RoleManagement>()
        .AddScoped<LearnerManagement>()
        .AddScoped<CustomerService>()
        .AddScoped<CustomerDirectory>()
        .AddScoped<CartService>();
}

public sealed class CommerceAccess(ITenantContext tenant, ICurrentUser user, SessionValidator session)
{
    public Domain.Tenancy.PlanTerms? Plan => session.Plan;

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

    public bool Can(StaffPermission action)
    {
        if (user.Role != TenantRole.TenantOwner)
        {
            return user.Role == TenantRole.TenantStaff && session.StaffActions.Contains(action.ToString());
        }
        return action switch
        {
            StaffPermission.AssignWork or StaffPermission.ViewAssignedWork => Plan?.Has("Assignments") != false,
            StaffPermission.RecordMeasurements => Plan?.Has("Measurements") != false,
            StaffPermission.RecordPayments => Plan?.Has("ManualPayments") != false,
            StaffPermission.EditCustomers => Plan?.Has("Customers") != false,
            _ => true
        };
    }

    public Guid Require(params StaffPermission[] alternatives)
    {
        _ = UserId;
        if (!alternatives.Any(Can))
        {
            throw ProblemException.Forbidden("staff_denied", "You no longer have permission for this action.");
        }
        return TenantId;
    }

    public OrderView Visible(OrderView view, bool management)
    {
        if (!management || Can(StaffPermission.ViewCustomers))
        {
            return view;
        }

        var fulfillment = view.Fulfillment;
        fulfillment.Address = null;
        for (int i = 0; i < fulfillment.Attempts.Count; i++)
        {
            fulfillment.Attempts[i] = fulfillment.Attempts[i] with { Address = null, Phone = null, Collector = null };
        }
        var history = view.History.Select(entry => entry.Status is "Address updated" or "Pickup selected"
            ? entry with { Reason = null } : entry).ToList();
        return view with { Phone = "", Email = "", WalkInId = null, History = history };
    }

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
