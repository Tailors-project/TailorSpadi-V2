using System.Security.Cryptography;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Staff;

public sealed record RespondToInvitation(Guid LinkId, string Action, string? Code = null, string? WorkPhone = null,
    string? EmergencyContact = null, bool CopyPhoto = false, byte[]? Photo = null) : ICommand<InvitationResponse>;

public sealed record InvitationResponse(string Business, string[] Roles, string EmploymentType, string Message,
    DateTime ExpiresAtUtc, string? StaffId = null);

public sealed class RespondToInvitationHandler(IAppDbContext db, ICurrentUser current, ITokenService tokens,
    IEmailSender email, IPublicUrlBuilder urls, Time.BusinessTime time, TimeProvider clock, IImageProcessor images, IFileStorage files)
    : ICommandHandler<RespondToInvitation, InvitationResponse>
{
    public async ValueTask<InvitationResponse> Handle(RespondToInvitation input, CancellationToken ct)
    {
        Guid userId = StaffMemberships.PlatformUser(current);
        await using var transaction = await db.LockOnboardingAsync(userId, ct);
        var user = await db.Users.SingleAsync(row => row.Id == userId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var invite = await db.StaffInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(row =>
            row.LinkId == input.LinkId && row.NormalizedEmail == user.NormalizedEmail
            && row.Status == "Pending" && row.ExpiresAtUtc > now, ct);
        if (invite == null)
        {
            throw ProblemException.NotFound("invite_unavailable", "Check the invited email address or request a new invitation.");
        }

        var shop = await db.Tenants.SingleAsync(t => t.Id == invite.TenantId, ct);
        if (shop.Status != TenantStatus.Active)
        {
            throw ProblemException.Conflict("inactive_business", "This business is unavailable.");
        }

        if (!StaffRole.Valid(invite.Roles, invite.EmploymentType, StaffRole.Read(shop.StaffRolesJson)))
        {
            throw ProblemException.Conflict("inactive_role", "Ask the owner to update this invitation.");
        }

        var response = new InvitationResponse(shop.BusinessName, invite.Roles, invite.EmploymentType, invite.Message, invite.ExpiresAtUtc);
        if (input.Action == "review")
        {
            return response;
        }

        invite.Revision = Guid.NewGuid();
        if (input.Action == "code")
        {
            string code = RandomNumberGenerator.GetInt32(10000000, 100000000).ToString(System.Globalization.CultureInfo.InvariantCulture);
            invite.CodeHash = tokens.HashToken($"{invite.LinkId}:{user.SecurityStamp}:{code}");
            invite.CodeExpiresAtUtc = now.AddMinutes(10);
            invite.Attempts = 0;
            await StaffInvitations.SaveAsync(db, ct);
            await transaction.CommitAsync(ct);
            await email.SendAsync(StaffMail.Create(time, urls, shop, invite, code), ct);
            return response;
        }

        if (input.Action is not ("accept" or "decline"))
        {
            throw ProblemException.BadRequest("invalid_action", "Choose an invitation response.");
        }

        if (invite.CodeHash == null || invite.CodeExpiresAtUtc <= now || invite.Attempts >= 5 ||
            tokens.HashToken($"{invite.LinkId}:{user.SecurityStamp}:{input.Code?.Trim()}") != invite.CodeHash)
        {
            if (invite.CodeHash != null && invite.Attempts < 5)
            {
                invite.Attempts++;
                await StaffInvitations.SaveAsync(db, ct);
                await transaction.CommitAsync(ct);
            }
            throw ProblemException.BadRequest("invalid_code", "Check the code or request a new one.");
        }

        string? photoKey = null;
        byte[]? photo = null;
        invite.CodeHash = null;
        user.EmailConfirmed = true;
        if (input.Action == "decline")
        {
            invite.Status = "Declined";
        }
        else
        {
            if (!PhonePolicy.IsValid(input.WorkPhone ?? ""))
            {
                throw ProblemException.BadRequest("phone", "Enter a valid work phone number.");
            }

            if (await db.HasBusinessAffiliationAsync(userId, ct))
            {
                throw ProblemException.Conflict("business_membership_exists", "Leave your current business before joining another.");
            }

            var membership = await db.TenantMemberships.IgnoreQueryFilters().SingleOrDefaultAsync(row =>
                row.TenantId == shop.Id && row.UserId == userId, ct);
            if (membership == null)
            {
                membership = new TenantMembership { Id = Guid.NewGuid(), UserId = userId, TenantId = shop.Id, CreatedAtUtc = now };
                db.TenantMemberships.Add(membership);
            }
            else if (membership.Role == TenantRole.Customer && !membership.IsActive)
            {
                throw ProblemException.Forbidden("inactive_member", "Contact the business before joining.");
            }

            membership.WasCustomer = membership.Role == TenantRole.Customer;
            membership.Role = TenantRole.TenantStaff;
            membership.IsActive = true;
            await StaffMemberships.RevokeAsync(db, membership, now, ct);

            var staffId = await db.StaffEmployments.IgnoreQueryFilters()
                .Where(row => row.TenantId == shop.Id && row.UserId == userId)
                .Select(row => row.StaffId).FirstOrDefaultAsync(ct);
            if (staffId == null)
            {
                shop.StaffPrefix ??= string.Concat(shop.BusinessName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(word => word.FirstOrDefault(char.IsLetterOrDigit)).Where(char.IsLetterOrDigit).Take(5)).ToUpperInvariant();
                if (shop.StaffPrefix.Length == 0)
                {
                    shop.StaffPrefix = "STF";
                }
                staffId = $"{shop.StaffPrefix}-{++shop.LastStaffNumber:D4}";
            }

            shop.Touch(now);
            var job = new StaffEmployment
            {
                TenantId = shop.Id, UserId = userId, StaffId = staffId, JoinedAtUtc = now, Roles = invite.Roles,
                EmploymentType = invite.EmploymentType, Skills = invite.Skills, WorkPhone = input.WorkPhone!.Trim(),
                EmergencyContact = CommerceInput.Text(input.EmergencyContact, 160, "emergency contact", false)
            };
            photo = input.CopyPhoto
                ? await db.PersonalProfiles.Where(p => p.Id == userId).Select(p => p.Photo).SingleOrDefaultAsync(ct)
                    ?? throw ProblemException.BadRequest("missing_photo", "Select another photograph or skip.")
                : input.Photo == null ? null : Identity.PersonalAccount.Compress(images, input.Photo);
            if (photo != null)
            {
                photoKey = $"staff/{job.TenantId:N}/{job.Id:N}-{Guid.NewGuid():N}.png";
                job.PhotoKey = photoKey;
                job.PhotoBytes = photo.LongLength;
            }
            if (job.EmploymentType == "Apprentice")
            {
                Training.Read(job, time).Store(job);
            }
            db.StaffEmployments.Add(job);
            invite.Status = "Accepted";
            invite.AcceptedAtUtc = now;
            response = response with { StaffId = staffId };
            var others = await db.StaffInvitations.IgnoreQueryFilters().Where(row =>
                row.Id != invite.Id && row.NormalizedEmail == user.NormalizedEmail && row.Status == "Pending"
                && row.ExpiresAtUtc > now).ToListAsync(ct);
            foreach (var other in others)
            {
                other.Status = "Unavailable";
                other.Revision = Guid.NewGuid();
                other.CodeHash = null;
                await StaffMemberships.NotifyOwnerAsync(db, other.TenantId, "A staff invitation is no longer available.", now, ct);
            }
        }

        db.Audit(clock, "staff." + input.Action, userId, shop.Id, recordId: invite.Id);
        try
        {
            if (photoKey != null)
            {
                await files.SaveAsync(photoKey, photo!, ct);
            }
            await StaffInvitations.SaveAsync(db, ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            if (photoKey != null)
            {
                await files.DeleteAsync(photoKey, CancellationToken.None);
            }
            throw;
        }
        return response;
    }
}
