using System.Net.Mail;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Staff;

public sealed record InviteInput(string Email, string[] Roles, string EmploymentType, string? Skills = null,
    string? Message = null, bool SendEmail = true);
public sealed record ManageInvitation(Guid? Id, string Action, InviteInput? Input = null) : ICommand<InvitationView>;
public sealed record InvitationView(Guid Id, string Email, string[] Roles, string EmploymentType, string Skills,
    string Message, string Status, DateTime SentAtUtc, DateTime ExpiresAtUtc, DateTime? AcceptedAtUtc, string? Link,
    bool DeliveryFailed = false)
{
    internal static InvitationView From(StaffInvitation invite, IPublicUrlBuilder urls, DateTime now) =>
        new(invite.Id, invite.Email, invite.Roles, invite.EmploymentType, invite.Skills, invite.Message,
            invite.State(now), invite.SentAtUtc, invite.ExpiresAtUtc, invite.AcceptedAtUtc,
            invite.State(now) == "Pending" ? StaffMail.Link(urls, invite) : null);
}

public sealed class StaffInvitations(IAppDbContext db, CommerceAccess access, IEmailSender mail, StaffAccess staff,
    IPublicUrlBuilder urls, Time.BusinessTime time, TimeProvider clock) : ICommandHandler<ManageInvitation, InvitationView>
{
    public async ValueTask<InvitationView> Handle(ManageInvitation request, CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        staff.Require(StaffPermission.InviteStaff);
        Guid tenant = access.TenantId;
        var now = clock.GetUtcNow().UtcDateTime;
        StaffInvitation invite;
        if (request is { Id: null, Action: "invite", Input: { } input })
        {
            string address = CommerceInput.Text(input.Email, 254, "email");
            if (!MailAddress.TryCreate(address, out var parsed) || parsed.Address != address || address.Contains('\n') || address.Contains('\r'))
            {
                throw ProblemException.BadRequest("invalid_email", "Enter a valid email address.");
            }

            string normalized = User.NormalizeEmail(address);
            var existing = await db.StaffInvitations.SingleOrDefaultAsync(row =>
                row.NormalizedEmail == normalized && row.Status == "Pending", ct);
            if (existing != null)
            {
                throw ProblemException.Conflict("already_invited", existing.State(now) == "Expired"
                    ? "This invitation expired. Resend it from Invitations." : "An invitation is already pending. Edit or resend it from Invitations.");
            }

            var member = await (from m in db.TenantMemberships
                                join user in db.Users on m.UserId equals user.Id
                                where user.NormalizedEmail == normalized && m.Role != TenantRole.Customer && m.Role != TenantRole.FormerStaff
                                select m).SingleOrDefaultAsync(ct);
            if (member != null)
            {
                throw ProblemException.Conflict("already_staff", member.IsActive
                    ? "Already a staff member." : "Reactivate this employee from All Staff.");
            }

            invite = new StaffInvitation { TenantId = tenant, Email = address, NormalizedEmail = normalized };
            db.StaffInvitations.Add(invite);
        }
        else
        {
            invite = await db.StaffInvitations.SingleOrDefaultAsync(row => row.Id == request.Id, ct)
                ?? throw ProblemException.NotFound("not_found", "Invitation not found.");
            if (!staff.Owner)
            {
                staff.CheckRoles(invite.Roles, invite.EmploymentType);
            }
            if (invite.Status != "Pending" || request.Action is not ("edit" or "resend" or "cancel")
                || (invite.State(now) == "Expired" && request.Action is not ("resend" or "cancel")))
            {
                throw ProblemException.Conflict("invite_closed", "Refresh invitations and check the current status.");
            }
        }

        if (request.Action == "cancel")
        {
            invite.Status = "Cancelled";
            invite.CodeHash = null;
            invite.Revision = Guid.NewGuid();
        }
        else
        {
            if (request.Action is "invite" or "edit")
            {
                var details = request.Input;
                if (details?.EmploymentType is not ("Full-time" or "Part-time" or "Contract" or "Apprentice"))
                {
                    throw ProblemException.BadRequest("invalid_roles", "Select valid roles and employment type. Learners must be apprentices.");
                }

                invite.Roles = details.Roles?.Distinct().ToArray() ?? [];
                invite.EmploymentType = details.EmploymentType;
                invite.Skills = CommerceInput.Text(details.Skills, 160, "skills", false);
                invite.Message = CommerceInput.Text(details.Message, 500, "message", false);
            }
            staff.CheckRoles(invite.Roles, invite.EmploymentType);
            invite.Renew(now);
        }

        staff.Shop.Touch(now);
        if (request.Action != "cancel")
        {
            Subscriptions.PlanUsage.Require(access.Plan, invite.EmploymentType == "Apprentice" ? "Learners" : "Staff");
        }
        db.Audit(clock, "staff." + request.Action, access.UserId, tenant, recordId: invite.Id);
        await SaveAsync(db, ct);
        if (request.Action != "cancel" && request.Input?.SendEmail != false)
        {
            var shop = staff.Shop;
            var message = StaffMail.Create(time, urls, shop, invite);
            try
            {
                await mail.SendAsync(message, ct);
            }
            catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException)
            {
                return InvitationView.From(invite, urls, now) with { DeliveryFailed = true };
            }
        }
        return InvitationView.From(invite, urls, now);
    }

    internal static async Task SaveAsync(IAppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || db.IsUniqueViolation(ex))
        {
            throw ProblemException.Conflict("staff_changed", "The invitation or membership changed. Refresh and try again.");
        }
    }
}
