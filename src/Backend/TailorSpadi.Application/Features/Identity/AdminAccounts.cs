using System.Net;
using System.Net.Mail;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Identity;

public sealed record ManageAdmin(string Action, Guid? Id = null, string? Email = null, string? Role = null) : ICommand<AdminResult>;
public sealed record AcceptAdmin(string Token, string Password) : ICommand<AdminResult>;
public sealed record AdminResult(bool DeliveryFailed = false);

public sealed class AdminAccounts(IAppDbContext db, ICurrentUser caller, ITenantContext host, TimeProvider clock,
    ITokenService tokens, IPasswordService passwords, SessionService sessions, IPublicUrlBuilder urls, IEmailSender mail, Tenants.PlatformPolicy policy)
    : ICommandHandler<ManageAdmin, AdminResult>, ICommandHandler<AcceptAdmin, AdminResult>
{
    public async ValueTask<AdminResult> Handle(ManageAdmin command, CancellationToken ct)
    {
        await using var transaction = await db.LockAdministratorsAsync(ct);
        // Recheck after acquiring the lock in case a concurrent change removed the caller's authority.
        if (caller.Scope != AuthScope.Admin || caller.Id is not Guid actor ||
            !await db.Users.AnyAsync(u => u.Id == actor && u.IsActive && u.IsPlatformAdmin && u.AdminRole == AdminRole.Super, ct))
        {
            throw ProblemException.Forbidden("admin_denied", "Super Admin access is required.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        EmailMessage? message = null;
        if (command.Action is "invite" or "resend" or "cancel")
        {
            AdminInvitation invite;
            if (command.Action == "invite")
            {
                string address = command.Email?.Trim() ?? "";
                if (address.Length > 254 || !MailAddress.TryCreate(address, out var parsed) ||
                    parsed.Address != address || !address.Contains('.') || address.Contains('\n') || address.Contains('\r'))
                {
                    throw Invalid("Enter a valid email address.");
                }
                string normalized = User.NormalizeEmail(address);
                if (await db.AdminInvitations.AnyAsync(i => i.NormalizedEmail == normalized && i.ClosedAtUtc == null, ct))
                {
                    throw Invalid("Resend or cancel the existing invitation.");
                }
                invite = new AdminInvitation { Email = address, NormalizedEmail = normalized, Role = Role(command.Role) };
                db.AdminInvitations.Add(invite);
            }
            else
            {
                invite = await db.AdminInvitations.SingleOrDefaultAsync(i => i.Id == command.Id && i.ClosedAtUtc == null, ct)
                    ?? throw Invalid("This invitation is no longer available.");
            }
            if (command.Action == "cancel")
            {
                invite.ClosedAtUtc = now;
            }
            else
            {
                await CheckAddress(invite.NormalizedEmail, ct);
                string token = tokens.GenerateOpaqueToken();
                invite.TokenHash = tokens.HashToken(token);
                invite.ExpiresAtUtc = now.AddHours(24);
                string link = urls.Platform("/admin/accept#token=" + Uri.EscapeDataString(token));
                string subject = $"Join {policy.Settings.Name} as a {invite.Role} Admin";
                const string body = "Verify your email and create your own password. This link works once and expires in 24 hours.";
                message = new(invite.Email, subject, $"{body}\n\n{link}",
                    $"""
                    <!doctype html><html lang="en"><head><meta name="viewport" content="width=device-width,initial-scale=1"></head>
                    <body style="font:16px/1.6 Arial,sans-serif;color:#164a41"><main style="max-width:540px;margin:auto;padding:24px">
                    {BusinessMail.Header(policy)}<h1>{System.Net.WebUtility.HtmlEncode(subject)}</h1><p>{body}</p>
                    <p><a style="display:inline-block;background:#164a41;color:white;padding:12px 18px" href="{WebUtility.HtmlEncode(link)}">Verify email and join</a></p>
                    <p>If you did not expect this invitation, ignore this email.</p></main></body></html>
                    """);
            }
            db.Audit(clock, "admin." + command.Action, actor, null, invite.Role.ToString(), invite.Id);
        }
        else
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == command.Id && u.IsPlatformAdmin && u.ArchivedAtUtc == null, ct)
                ?? throw Invalid("Select an existing administrator.");
            var previous = user.AdminRole;
            bool wasSuper = user.IsActive && previous == AdminRole.Super;
            switch (command.Action)
            {
                case "role":
                    user.AdminRole = Role(command.Role);
                    break;
                case "archive":
                case "deactivate":
                    if (actor == user.Id)
                    {
                        throw Invalid("You cannot deactivate or archive yourself.");
                    }
                    user.IsActive = false;
                    if (command.Action == "archive")
                    {
                        user.ArchivedAtUtc = now;
                    }
                    break;
                case "reactivate" when !user.IsActive:
                    user.IsActive = true;
                    break;
                default:
                    throw Invalid("Choose a valid administrator action.");
            }
            if (wasSuper && (!user.IsActive || user.AdminRole != AdminRole.Super) &&
                !await db.Users.AnyAsync(u => u.Id != user.Id && u.IsPlatformAdmin && u.IsActive && u.AdminRole == AdminRole.Super, ct))
            {
                throw Invalid("Keep at least one active Super Admin.");
            }
            if (!user.IsActive || previous != user.AdminRole)
            {
                var grants = await db.SupportGrants.Where(g => g.AdministratorId == user.Id && g.ClosedAtUtc == null
                    && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > now)).ToListAsync(ct);
                foreach (var grant in grants)
                {
                    grant.ClosedAtUtc = now;
                    grant.Revision = Guid.NewGuid();
                    db.Audit(clock, "support.revoke", actor, grant.TenantId, "Administrator access changed", grant.Id);
                }
            }
            user.RotateSecurityStamp();
            await sessions.RevokeSessionsAsync(user.Id, null, ct);
            db.Audit(clock, "admin." + command.Action, actor, null, recordId: user.Id,
                previousValue: previous.ToString(), newValue: user.AdminRole.ToString());
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        if (message != null)
        {
            if (!mail.IsConfigured)
            {
                db.Audit(clock, "email.failed", actor, null);
                await db.SaveChangesAsync(ct);
                return new(true);
            }
            try
            {
                await mail.SendAsync(message, ct);
            }
            catch (Exception error) when (error is SmtpException or InvalidOperationException or IOException or FormatException)
            {
                db.Audit(clock, "admin.email-failed", actor, null);
                await db.SaveChangesAsync(ct);
                return new(true);
            }
        }
        return new();
    }

    public async ValueTask<AdminResult> Handle(AcceptAdmin command, CancellationToken ct)
    {
        if (host.TenantId != null || string.IsNullOrWhiteSpace(command.Token) || command.Token.Length > 256)
        {
            throw Invalid("Invalid invitation.");
        }
        await using var transaction = await db.LockAdministratorsAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        string hash = tokens.HashToken(command.Token);
        var invite = await db.AdminInvitations.SingleOrDefaultAsync(i => i.TokenHash == hash &&
            i.ClosedAtUtc == null && i.ExpiresAtUtc > now, ct) ?? throw Invalid("This invitation is invalid or has expired.");
        if (PasswordPolicy.Validate(command.Password, invite.Email) is string problem)
        {
            throw Invalid(problem);
        }
        await CheckAddress(invite.NormalizedEmail, ct);
        var user = new User
        {
            Id = Guid.NewGuid(), Email = invite.Email, NormalizedEmail = invite.NormalizedEmail,
            IsPlatformAdmin = true, AdminRole = invite.Role, EmailConfirmed = true, CreatedAtUtc = now
        };
        user.PasswordHash = passwords.Hash(user, command.Password);
        db.Users.Add(user);
        invite.ClosedAtUtc = now;
        db.Audit(clock, "admin.accept", user.Id, null, invite.Role.ToString(), invite.Id);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (db.IsUniqueViolation(ex))
        {
            throw Invalid("This email is already in use.");
        }
        return new();
    }

    private async Task CheckAddress(string normalized, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct))
        {
            throw Invalid("Choose an email that is not already registered.");
        }
    }

    private static AdminRole Role(string? value) => Enum.TryParse<AdminRole>(value, out var role) &&
        Enum.IsDefined(role) && role.ToString() == value ? role : throw Invalid("Choose an administrator role.");

    private static ProblemException Invalid(string message) => ProblemException.BadRequest("admin_action", message);
}
