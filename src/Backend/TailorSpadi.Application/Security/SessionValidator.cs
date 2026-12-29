using TailorSpadi.Application.Features.Subscriptions;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Security;

/// <summary>The identity facts carried by a validated access token.</summary>
public sealed record SessionClaims(Guid UserId, AuthScope Scope, Guid? TenantId, string? Role, string SecurityStamp);

/// <summary>
/// Checks, on every protected request, that a cryptographically valid token still describes a live session:
/// the right host, an active user, the current security stamp and an active membership.
/// </summary>
public sealed class SessionValidator(IAppDbContext db, ITenantContext tenantContext, TimeProvider clock)
{
    public PlanTerms? Plan { get; private set; }
    // Scoped to the current request. Never cache delegated rights in an access token.
    public string[] StaffActions { get; private set; } = [];

    /// <summary>Returns null when the session is valid, otherwise a short internal reason (never shown to users).</summary>
    public async Task<string?> ValidateAsync(SessionClaims claims, CancellationToken cancellationToken)
    {
        if (claims.Scope == AuthScope.Tenant)
        {
            if (tenantContext.TenantId is not { } hostTenant || claims.TenantId != hostTenant)
            {
                return "tenant-mismatch";
            }
        }
        else if (tenantContext.TenantId is not null || claims.TenantId is not null)
        {
            return "scope-host-mismatch";
        }

        User? user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == claims.UserId, cancellationToken);
        if (user is null || !user.IsActive || (claims.Scope != AuthScope.Tenant && user.SecurityStamp != claims.SecurityStamp))
        {
            return "user-invalid";
        }

        if ((claims.Scope == AuthScope.Admin) != user.IsPlatformAdmin)
        {
            return "admin-separation";
        }

        if (claims.Scope == AuthScope.Admin)
        {
            return user.AdminRole is { } role && claims.Role == role.ToString() ? null : "admin-role";
        }

        if (claims.Scope == AuthScope.Platform)
        {
            return null;
        }

        TenantMembership? membership = await db.TenantMemberships.AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.TenantId == claims.TenantId && candidate.UserId == claims.UserId,
                cancellationToken);
        if (membership is null || !membership.IsActive || membership.Role.ToString() != claims.Role
            || user.SecurityStamp + membership.StaffSessionId?.ToString("N") != claims.SecurityStamp)
        {
            return "membership-invalid";
        }

        Plan = await PlanUsage.Current(db, membership.TenantId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (membership.Role == TenantRole.TenantStaff)
        {
            var assignment = await (from job in db.StaffEmployments.AsNoTracking()
                                    join shop in db.Tenants on job.TenantId equals shop.Id
                                    where job.UserId == claims.UserId && job.TenantId == claims.TenantId && job.EndedAtUtc == null
                                    select new { Job = job, shop.StaffRolesJson }).SingleOrDefaultAsync(cancellationToken);
            if (assignment != null)
            {
                if (Plan != null && !Plan.Has(assignment.Job.EmploymentType == "Apprentice" ? "Learners" : "Staff"))
                {
                    return "plan-suspended";
                }
                StaffActions = PlanUsage.Allowed(StaffRole.Effective(StaffRole.Read(assignment.StaffRolesJson), assignment.Job), Plan);
            }
        }
        return null;
    }
}
