using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Staff;

public sealed record StaffProfile(string StaffId, Guid Id, string Name, string Email, string[] Roles, string EmploymentType,
    DateTime JoinedAtUtc, string Status, DateTime? EndedAtUtc, string? WorkPhone, string? Skills,
    string? EmergencyContact, string? InternalNotes, string Business, string? Logo, string? TrainingStatus, EmploymentOffer? Offer);
public sealed record StaffDirectory(List<StaffProfile> Members, List<InvitationView> Invitations);
public sealed record GetStaff : IQuery<StaffDirectory>;
public sealed record MyMembership : IQuery<StaffProfile?>;
public sealed record StaffEdit(string? WorkPhone = null, string? Skills = null, string? EmergencyContact = null,
    string? InternalNotes = null, string? Password = null, string? EmploymentType = null);
public sealed record ChangeStaff(Guid Id, string Action, StaffEdit Input, bool Personal) : ICommand<Unit>;

public sealed class StaffMemberships(IAppDbContext db, ICurrentUser current, CommerceAccess access, StaffAccess staff, IPublicUrlBuilder urls,
    IPasswordService passwords, TimeProvider clock)
    : IQueryHandler<GetStaff, StaffDirectory>, IQueryHandler<MyMembership, StaffProfile?>, ICommandHandler<ChangeStaff, Unit>
{
    internal static Guid PlatformUser(ICurrentUser user) =>
        user.Scope == AuthScope.Platform && user.Id is { } id && user.TenantId == null
            ? id : throw ProblemException.Forbidden("platform_required", "Sign in to your personal account.");

    private IQueryable<StaffProfile> Profiles(bool personal)
    {
        Guid id = personal ? PlatformUser(current) : access.TenantId;
        return from job in db.StaffEmployments.IgnoreQueryFilters()
               where personal ? job.UserId == id && job.EndedAtUtc == null : job.TenantId == id
               join member in db.TenantMemberships.IgnoreQueryFilters() on new { job.UserId, job.TenantId }
                   equals new { member.UserId, member.TenantId }
               join user in db.Users on job.UserId equals user.Id
               join shop in db.Tenants on job.TenantId equals shop.Id
               orderby job.JoinedAtUtc descending
               select new StaffProfile(job.StaffId, job.Id, user.FirstName + " " + user.LastName, user.Email,
                   job.Roles, job.EmploymentType, job.JoinedAtUtc, job.ExitReason ?? (member.IsActive ? "Active" : "Deactivated"),
                   job.EndedAtUtc, !personal || member.IsActive ? job.WorkPhone : null, !personal || member.IsActive ? job.Skills : null,
                   !personal || member.IsActive ? job.EmergencyContact : null, personal || job.UserId == current.Id ? null : job.InternalNotes,
                   shop.BusinessName, shop.LogoStorageKey == null ? null : shop.Subdomain,
                   job.EmploymentType == "Apprentice" ? Training.Read(job).Status : null,
                   personal && job.OfferExpiresAtUtc != null ? Training.Read(job).Offer : null);
    }

    public async ValueTask<StaffDirectory> Handle(GetStaff request, CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        staff.Require(StaffPermission.ViewStaff);
        var members = await Profiles(false).ToListAsync(ct);
        if (!staff.Owner)
        {
            members = members.Select(row => row with
            {
                EmergencyContact = staff.Has(StaffPermission.ViewEmergencyContacts) ? row.EmergencyContact : null,
                InternalNotes = staff.Has(StaffPermission.ManageInternalNotes) ? row.InternalNotes : null
            }).ToList();
            if (!staff.Has(StaffPermission.InviteStaff))
            {
                return new(members, []);
            }
        }
        var invites = await db.StaffInvitations.AsNoTracking().OrderByDescending(row => row.SentAtUtc).ToListAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        return new(members, invites.Where(row => staff.Owner || row.Roles.All(name => staff.Roles.Any(r => r.Name == name && staff.CanAssign(r)))).Select(row => InvitationView.From(row, urls, now)).ToList());
    }

    public async ValueTask<StaffProfile?> Handle(MyMembership request, CancellationToken ct)
    {
        var profile = await Profiles(true).SingleOrDefaultAsync(ct);
        return profile?.Logo is { } host ? profile with { Logo = urls.Tenant(host, "/api/tenant/current/logo") } : profile;
    }

    public async ValueTask<Unit> Handle(ChangeStaff request, CancellationToken ct)
    {
        Guid actor = request.Personal ? PlatformUser(current) : access.UserId;
        if (!request.Personal)
        {
            await staff.LoadAsync(ct);
            staff.Require(request.Action switch
            {
                "profile" => StaffPermission.EditStaff,
                "remove" => StaffPermission.RemoveStaff,
                _ => StaffPermission.ChangeStaffStatus
            });
        }
        Guid? tenant = request.Personal ? null : access.TenantId;
        var job = await db.StaffEmployments.IgnoreQueryFilters().SingleOrDefaultAsync(row =>
            row.Id == request.Id && row.EndedAtUtc == null && (request.Personal ? row.UserId == actor : row.TenantId == tenant), ct)
            ?? throw ProblemException.NotFound("staff_missing", "Current employment not found.");
        if (!request.Personal && job.UserId == actor)
        {
            throw ProblemException.Forbidden("staff_denied", "Use your personal membership page.");
        }
        var member = await db.TenantMemberships.IgnoreQueryFilters().SingleAsync(row =>
            row.UserId == job.UserId && row.TenantId == job.TenantId && row.Role == TenantRole.TenantStaff, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var input = request.Input;
        var training = job.EmploymentType == "Apprentice" ? Training.Read(job) : null;
        if (training?.Status == "Completed" && request.Action != "leave")
        {
            throw ProblemException.Conflict("completed", "Use the training record to manage completed apprenticeships.");
        }
        switch (request.Action)
        {
            case "profile" when !request.Personal || member.IsActive:
                if (!PhonePolicy.IsValid(input.WorkPhone ?? ""))
                {
                    throw ProblemException.BadRequest("phone", "Enter a valid work phone number.");
                }

                job.WorkPhone = input.WorkPhone!.Trim();
                job.Skills = CommerceInput.Text(input.Skills, 160, "skills", false);
                if (request.Personal)
                {
                    job.EmergencyContact = CommerceInput.Text(input.EmergencyContact, 160, "emergency contact", false);
                }
                else
                {
                    if (staff.Has(StaffPermission.ManageInternalNotes))
                    {
                        job.InternalNotes = CommerceInput.Text(input.InternalNotes, 500, "internal notes", false);
                    }
                    if (input.EmploymentType is "Full-time" or "Part-time" or "Contract" && job.EmploymentType != "Apprentice")
                    {
                        job.EmploymentType = input.EmploymentType;
                    }
                }
                break;
            case "deactivate" when !request.Personal && member.IsActive:
            case "reactivate" when !request.Personal && !member.IsActive:
                member.IsActive = !member.IsActive;
                if (training != null)
                {
                    training.Status = member.IsActive ? "Active" : "Suspended";
                    training.Store(job);
                }
                await RevokeAsync(db, member, now, ct);
                break;
            case "remove" when !request.Personal:
            case "leave" when request.Personal:
                if (request.Personal)
                {
                    var user = await db.Users.SingleAsync(row => row.Id == actor, ct);
                    if (string.IsNullOrEmpty(input.Password) || passwords.Verify(user, user.PasswordHash, input.Password) == PasswordVerification.Failed)
                    {
                        throw ProblemException.BadRequest("wrong_password", "Check your current password.");
                    }
                    await NotifyOwnerAsync(db, job.TenantId, $"Staff member {job.StaffId} left the business.", now, ct);
                }
                if (training != null)
                {
                    if (training.Status != "Completed")
                    {
                        training.Status = "Withdrawn";
                    }
                    training.Outcome = "Left";
                    training.Store(job);
                }
                await EndAsync(db, job, member, request.Personal ? "Voluntary exit" : "Removed", now, ct);
                break;
            default:
                throw ProblemException.Conflict("staff_action", "This action is unavailable. Refresh your membership.");
        }

        job.Revision = Guid.NewGuid();
        db.Audit(clock, "staff." + request.Action, actor, job.TenantId, job.StaffId, job.Id);
        await StaffInvitations.SaveAsync(db, ct);
        return Unit.Value;
    }

    internal static async Task EndAsync(IAppDbContext db, StaffEmployment job, TenantMembership member,
        string reason, DateTime now, CancellationToken ct)
    {
        await WorkBoard.ReleaseAsync(db, job, now, ct);
        job.EndedAtUtc = now;
        job.ExitReason = reason;
        member.Role = member.WasCustomer ? TenantRole.Customer : TenantRole.FormerStaff;
        member.IsActive = member.WasCustomer;
        member.WasCustomer = false;
        await RevokeAsync(db, member, now, ct);
    }

    public static async Task SuspendForFreePlanAsync(IAppDbContext db, Guid shop, DateTime now, CancellationToken ct)
    {
        var team = await (from member in db.TenantMemberships.IgnoreQueryFilters()
                          join job in db.StaffEmployments.IgnoreQueryFilters() on member.UserId equals job.UserId
                          where member.TenantId == shop && member.IsActive && member.Role == TenantRole.TenantStaff
                              && job.TenantId == shop && job.EndedAtUtc == null
                          select new { Member = member, Job = job }).ToListAsync(ct);
        foreach (var row in team)
        {
            row.Member.IsActive = false;
            row.Job.Revision = Guid.NewGuid();
            if (row.Job.EmploymentType == "Apprentice")
            {
                var training = Training.Read(row.Job);
                training.Status = "Suspended";
                training.Store(row.Job);
            }
            await RevokeAsync(db, row.Member, now, ct);
        }
    }

    internal static async Task RevokeAsync(IAppDbContext db, TenantMembership member, DateTime now, CancellationToken ct)
    {
        member.StaffSessionId = Guid.NewGuid();
        var tokens = await db.RefreshTokens.Where(token => token.TenantId == member.TenantId
            && token.UserId == member.UserId && token.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var token in tokens)
        {
            token.Revoke(now);
        }
    }

    internal static async Task NotifyOwnerAsync(IAppDbContext db, Guid tenant, string message, DateTime now, CancellationToken ct)
    {
        var owner = await db.Tenants.Where(shop => shop.Id == tenant).Select(shop => shop.CreatedByUserId).SingleAsync(ct);
        db.Notifications.Add(new Notification
        {
            TenantId = tenant, RecipientId = owner, Management = true, EventKey = "staff-" + Guid.NewGuid(),
            Message = message, Path = "/backoffice/staff", CreatedAtUtc = now
        });
    }
}
