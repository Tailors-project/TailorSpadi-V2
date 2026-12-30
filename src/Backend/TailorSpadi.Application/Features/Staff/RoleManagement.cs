using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Staff;

public sealed record AccessChange(Guid Version, string Name, string[] Permissions, bool Disabled = false,
    string? Replacement = null, Guid? Member = null, string[]? Roles = null, string[]? Restrictions = null,
    string? Confirmation = null, bool Create = false);
public sealed record MemberAccess(Guid Id, string StaffId, string Name, string[] Roles, string[] Grants, string[] Restrictions,
    string[] Effective, string EmploymentType);
public sealed record SavedAccess(Guid TenantId, Guid[] Recipients);
public sealed record AccessImpact(MemberAccess Before, MemberAccess After);

public sealed class RoleManagement(IAppDbContext db, CommerceAccess access, StaffAccess staff, TimeProvider clock)
{
    public async Task<object> ReadAsync(CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        if (!staff.Owner)
        {
            return new { actions = staff.Apprentice ? staff.Actions.Append("MyTraining") : staff.Actions, roles = staff.Roles.Where(role => !role.Disabled && staff.CanAssign(role))
                .Select(role => new { role.Name }), version = staff.Shop.ConcurrencyStamp };
        }

        var jobs = await MembersAsync(ct);
        return new
        {
            staff.Actions, staff.Roles, version = staff.Shop.ConcurrencyStamp,
            requires = Permissions.Requires.ToDictionary(item => item.Key.ToString(), item => item.Value.Select(permission => permission.ToString()).ToArray()),
            members = jobs.Select(row => Describe(row.Job, row.Name, staff.Roles))
        };
    }

    private sealed record Employee(StaffEmployment Job, string Name);

    private Task<List<Employee>> MembersAsync(CancellationToken ct) =>
        (from job in db.StaffEmployments
         join user in db.Users on job.UserId equals user.Id
         where job.EndedAtUtc == null
         orderby job.Id
         select new Employee(job, user.FirstName + " " + user.LastName)).ToListAsync(ct);

    private void CheckFeatures(string[] actions)
    {
        if (Subscriptions.PlanUsage.Allowed(actions, access.Plan).Length != actions.Length)
        {
            throw ProblemException.Forbidden("plan_feature", "The plan does not include all selected features.");
        }
    }

    private static MemberAccess Describe(StaffEmployment job, string name, StaffRole[] roles) =>
        new(job.Id, job.StaffId, name, job.Roles, job.Grants, job.Restrictions, StaffRole.Effective(roles, job), job.EmploymentType);

    private static StaffPermission[] Parse(string[]? values)
    {
        if (values == null || values.Any(value => !Enum.IsDefined(typeof(StaffPermission), value ?? "")))
        {
            throw ProblemException.BadRequest("permission", "Select valid permissions.");
        }
        return values.Distinct().Select(Enum.Parse<StaffPermission>).ToArray();
    }

    public async Task<object> ChangeAsync(AccessChange input, CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        var shop = staff.Shop;
        bool individual = input.Member.HasValue;
        if (!individual)
        {
            access.RequireManager();
        }
        else
        {
            staff.Require(StaffPermission.AssignRoles);
        }
        if (shop.ConcurrencyStamp != input.Version)
        {
            throw ProblemException.Conflict("access_changed", "Access has changed. Refresh and preview again.");
        }

        var jobs = await MembersAsync(ct);
        var roles = staff.Roles;
        var now = clock.GetUtcNow().UtcDateTime;
        var changes = new List<AccessImpact>();
        var invitations = new List<StaffInvitation>();
        string label;
        string[] added = [], removed = [];
        if (individual)
        {
            var employee = jobs.SingleOrDefault(row => row.Job.Id == input.Member)
                ?? throw ProblemException.NotFound("staff_missing", "Employee unavailable.");
            var job = employee.Job;
            if (job.EmploymentType == "Apprentice" && Training.Read(job).Status == "Completed")
            {
                throw ProblemException.Conflict("completed", "Manage this learner through the training record.");
            }
            var before = Describe(job, employee.Name, roles);
            staff.CheckRoles(input.Roles ?? [], job.EmploymentType);
            if (!staff.Owner)
            {
                if (job.UserId == access.UserId || input.Permissions is not { Length: 0 } || input.Restrictions?.Length > 0)
                {
                    throw ProblemException.Forbidden("staff_denied", "Only owners can set overrides.");
                }
                staff.CheckRoles(job.Roles, job.EmploymentType);
            }
            else
            {
                job.Grants = Parse(input.Permissions).Select(action => action.ToString()).ToArray();
                job.Restrictions = Parse(input.Restrictions ?? []).Select(action => action.ToString()).ToArray();
            }
            job.Roles = input.Roles!.Distinct().ToArray();
            label = job.StaffId;
            var after = Describe(job, employee.Name, roles);
            var extra = after.Effective.Except(before.Effective).ToArray();
            if (job.Grants.Except(before.Grants).Any() || before.Restrictions.Except(job.Restrictions).Any())
            {
                Subscriptions.PlanUsage.Require(access.Plan, "Overrides");
            }
            CheckFeatures(extra);
            if (!staff.Owner && after.Effective.Except(before.Effective).Except(staff.Actions).Any())
            {
                throw ProblemException.Forbidden("staff_denied", "You cannot grant access beyond your own.");
            }
            changes.Add(new(before, after));
        }
        else
        {
            label = CommerceInput.Text(input.Name, 48, "role name");
            var old = roles.SingleOrDefault(role => string.Equals(role.Name, label, StringComparison.OrdinalIgnoreCase));
            if (input.Create != (old == null))
            {
                throw ProblemException.Conflict("role_exists", "Check the role name and refresh before editing existing roles.");
            }
            if (old?.Name != null && old.Name != label || string.Equals(label, "Business Owner", StringComparison.OrdinalIgnoreCase)
                || old == null && (input.Disabled || roles.Length >= 64))
            {
                throw ProblemException.BadRequest("role_name", "Choose a unique role name.");
            }
            var actions = StaffRole.Expand(Parse(input.Permissions));
            var updated = new StaffRole(label, actions, input.Disabled, old?.Custom ?? true);
            added = actions.Except(old?.Permissions ?? []).ToArray();
            if (old == null || old.Custom && added.Length > 0)
            {
                Subscriptions.PlanUsage.Require(access.Plan, "CustomRoles");
            }
            CheckFeatures(added);
            removed = (old?.Permissions ?? []).Except(actions).ToArray();
            roles = roles.Where(role => role.Name != label).Append(updated).ToArray();
            foreach (var row in jobs.Where(row => row.Job.Roles.Contains(label)))
            {
                var before = Describe(row.Job, row.Name, staff.Roles);
                if (input.Disabled)
                {
                    row.Job.Roles = Replace(row.Job.Roles, row.Job.EmploymentType);
                }
                changes.Add(new(before, Describe(row.Job, row.Name, roles)));
            }
            if (input.Disabled)
            {
                var offers = await db.StaffEmployments.AsNoTracking().Where(row => row.OfferExpiresAtUtc > now).ToListAsync(ct);
                if (offers.Any(row => Training.Read(row).Offer!.Roles.Contains(label)))
                {
                    throw ProblemException.Conflict("offered_role", "This role is part of a pending employment offer.");
                }
                var pending = await db.StaffInvitations.Where(row => row.Status == "Pending" && row.ExpiresAtUtc > now).ToListAsync(ct);
                foreach (var invite in pending.Where(row => row.Roles.Contains(label)))
                {
                    invite.Roles = Replace(invite.Roles, invite.EmploymentType);
                    invite.Renew(now);
                    invitations.Add(invite);
                }
            }
            shop.StaffRolesJson = JsonSerializer.Serialize(roles);
        }

        var pendingCount = invitations.Count;
        var confirmation = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            input = input with { Confirmation = null }, changes, added, removed,
            pending = invitations.Select(row => row.Id).Order()
        })));
        if (input.Confirmation == null)
        {
            if (!staff.Owner)
            {
                return new { confirmation, roles = changes.Single().After.Roles };
            }
            return new { confirmation, changes, added, removed, pendingCount };
        }
        if (input.Confirmation != confirmation)
        {
            throw ProblemException.Conflict("preview_changed", "The preview changed. Review access again.");
        }

        foreach (var change in changes)
        {
            var job = jobs.Single(row => row.Job.Id == change.Before.Id).Job;
            job.Revision = Guid.NewGuid();
            AuditChanges("staff.access", job.StaffId, job.Id, Summary(change.Before), Summary(change.After));
        }
        if (!individual)
        {
            AuditChanges("staff.role", label, shop.Id, removed, added.Append(input.Disabled ? "Disabled" : "Enabled"));
        }
        shop.Touch(now);
        await StaffInvitations.SaveAsync(db, ct);
        var affected = changes.Select(change => change.After.Id).ToHashSet();
        return new SavedAccess(shop.Id, jobs.Where(row => affected.Contains(row.Job.Id)).Select(row => row.Job.UserId).ToArray());

        static IEnumerable<string> Summary(MemberAccess row) =>
            row.Roles.Select(value => "Role " + value)
                .Concat(row.Grants.Select(value => "Grant " + value))
                .Concat(row.Restrictions.Select(value => "Block " + value))
                .Concat(row.Effective.Select(value => "Access " + value));

        void AuditChanges(string action, string detail, Guid id, IEnumerable<string> before, IEnumerable<string> after)
        {
            var lost = before.Except(after).Chunk(3).ToArray();
            var gained = after.Except(before).Chunk(3).ToArray();
            for (int i = 0; i < Math.Max(lost.Length, gained.Length); i++)
            {
                db.Audit(clock, action, access.UserId, shop.Id, detail, id,
                    string.Join(", ", lost.ElementAtOrDefault(i) ?? []),
                    string.Join(", ", gained.ElementAtOrDefault(i) ?? []));
            }
        }

        string[] Replace(string[] names, string type)
        {
            var next = names.Where(name => name != label).ToList();
            if (!string.IsNullOrEmpty(input.Replacement))
            {
                next.Add(input.Replacement);
            }
            var result = next.Distinct().ToArray();
            if (!StaffRole.Valid(result, type, roles))
            {
                throw ProblemException.Conflict("role_in_use", "Reassign affected staff and pending invitations first.");
            }
            return result;
        }
    }
}
