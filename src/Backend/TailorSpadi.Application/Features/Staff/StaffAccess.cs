using TailorSpadi.Application.Features.Subscriptions;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Staff;

public sealed class StaffAccess(IAppDbContext db, CommerceAccess access, ICurrentUser current)
{
    public bool Apprentice { get; private set; }
    public bool Owner => current.Role == TenantRole.TenantOwner;
    public string[] Actions { get; private set; } = [];
    public StaffRole[] Roles { get; private set; } = [];
    public Tenant Shop { get; private set; } = null!;

    public async Task LoadAsync(CancellationToken ct)
    {
        var userId = access.UserId;
        Shop = await db.Tenants.SingleAsync(row => row.Id == access.TenantId, ct);
        Roles = StaffRole.Read(Shop.StaffRolesJson);
        if (Owner)
        {
            Actions = Enum.GetNames<StaffPermission>();
            return;
        }

        var job = await db.StaffEmployments.AsNoTracking().SingleOrDefaultAsync(row =>
            row.UserId == userId && row.EndedAtUtc == null, ct);
        Apprentice = job?.EmploymentType == "Apprentice";
        Actions = job == null ? [] : PlanUsage.Allowed(StaffRole.Effective(Roles, job), access.Plan);
    }

    public bool Has(StaffPermission action) => Actions.Contains(action.ToString());

    public void Require(StaffPermission action)
    {
        if (!Has(action))
        {
            throw ProblemException.Forbidden("staff_denied", "You no longer have permission for this action.");
        }
    }

    public bool CanAssign(StaffRole role) => Owner || role.Permissions.All(Actions.Contains)
        && !role.Permissions.Any(action => action is "InviteStaff" or "EditStaff" or "ChangeStaffStatus"
            or "RemoveStaff" or "AssignRoles" or "ViewStaff" or "ManageInternalNotes" or "ViewEmergencyContacts");

    public void CheckRoles(string[] names, string type)
    {
        if (!StaffRole.Valid(names, type, Roles))
        {
            throw ProblemException.BadRequest("invalid_roles", "Select active roles. Apprentices must have only the Learner role.");
        }

        if (Roles.Any(role => names.Contains(role.Name) && !CanAssign(role)))
        {
            throw ProblemException.Forbidden("staff_denied", "You cannot assign that role.");
        }
    }
}
