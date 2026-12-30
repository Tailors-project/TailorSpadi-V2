using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Features.Tenants;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Identity;

public sealed record PersonalEdit(string FirstName, string LastName);
public sealed record EmailEdit(string Email, string? Password, string? Code);

public sealed class PersonalAccount(IAppDbContext db, ICurrentUser current, IPasswordService passwords,
    ITokenService tokens, SessionService sessions, IEmailSender mail, IPublicUrlBuilder urls,
    PlatformPolicy policy, IImageProcessor images, TimeProvider clock)
{
    private Guid Id => current.Id is Guid id && current.Scope is AuthScope.Platform or AuthScope.Tenant
        ? id : throw ProblemException.Forbidden("personal_account", "Use your personal account.");

    public async Task<object> ReadAsync(CancellationToken ct)
    {
        Guid id = Id;
        var user = await db.Users.SingleAsync(u => u.Id == id, ct);
        var photo = await db.PersonalProfiles.Where(p => p.Id == id).Select(p => p.Photo).SingleOrDefaultAsync(ct);
        return new { user.FirstName, user.LastName, user.Email, photo };
    }

    private async Task<PersonalProfile> ProfileAsync(Guid id, CancellationToken ct)
    {
        var profile = await db.PersonalProfiles.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (profile == null)
        {
            profile = new PersonalProfile { Id = id };
            db.PersonalProfiles.Add(profile);
        }
        return profile;
    }

    internal static byte[] Compress(IImageProcessor processor, byte[] upload)
    {
        try
        {
            return processor.ProcessLogo(upload).Content;
        }
        catch (InvalidImageException ex)
        {
            throw ProblemException.BadRequest("invalid_image", ex.Message);
        }
    }

    public async Task PhotoAsync(byte[]? upload, CancellationToken ct)
    {
        Guid id = Id;
        byte[]? photo = upload == null ? null : Compress(images, upload);
        await using var tx = await db.LockOnboardingAsync(id, ct);
        var profile = await ProfileAsync(id, ct);
        profile.Photo = photo;
        db.Audit(clock, "user.photo", id, null);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<User> RenameAsync(PersonalEdit edit, CancellationToken ct)
    {
        Guid id = Id;
        var user = await db.Users.SingleAsync(u => u.Id == id, ct);
        string before = $"{user.FirstName} {user.LastName}";
        string first = CommerceInput.Text(edit.FirstName, 80, "first name");
        string last = CommerceInput.Text(edit.LastName, 80, "last name");
        bool changed = first != user.FirstName || last != user.LastName;
        user.FirstName = first;
        user.LastName = last;
        if (changed)
        {
            db.Audit(clock, "user.name", id, null, recordId: id, previousValue: before, newValue: $"{first} {last}");
        }
        var owners = changed ? await OwnersAsync(id, ct) : [];
        await db.SaveChangesAsync(ct);
        await NotifyOwnersAsync(owners, "name");
        return user;
    }

    public async Task EmailAsync(EmailEdit edit, CancellationToken ct)
    {
        Guid id = Id;
        string address = CommerceInput.Text(edit.Email, 254, "email address");
        if (!MailAddress.TryCreate(address, out var parsed) || parsed.Address != address || address.Any(char.IsControl))
        {
            throw ProblemException.BadRequest("invalid_email", "Enter a valid email address.");
        }
        string normalized = User.NormalizeEmail(address);
        await using var tx = await db.LockOnboardingAsync(id, ct);
        var user = await db.Users.SingleAsync(u => u.Id == id, ct);
        var profile = await ProfileAsync(id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        string Hash(string code) => tokens.HashToken($"email:{id}:{user.SecurityStamp}:{normalized}:{code}");
        static ProblemException Taken() => ProblemException.Conflict("email_taken", "Choose another email address.");

        if (edit.Code == null)
        {
            if (string.IsNullOrEmpty(edit.Password) || passwords.Verify(user, user.PasswordHash, edit.Password) == PasswordVerification.Failed)
            {
                throw ProblemException.BadRequest("wrong_password", "The current password is incorrect.");
            }
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct))
            {
                throw Taken();
            }
            string code = RandomNumberGenerator.GetInt32(10000000, 100000000).ToString(System.Globalization.CultureInfo.InvariantCulture);
            profile.CodeHash = Hash(code);
            profile.ExpiresAtUtc = now.AddMinutes(10);
            profile.Attempts = 0;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await SendAsync(address, "Verify your new email", $"Your code is {code}. It expires in 10 minutes.", ct);
            return;
        }

        if (profile.CodeHash == null || profile.Attempts >= 5 || profile.ExpiresAtUtc <= now || profile.CodeHash != Hash(edit.Code.Trim()))
        {
            if (profile.CodeHash != null && profile.Attempts < 5)
            {
                profile.Attempts++;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            throw ProblemException.BadRequest("invalid_code", "Check your code or request a new one.");
        }

        var owners = await OwnersAsync(id, ct);
        string previous = user.Email;
        profile.CodeHash = null;
        user.Email = address;
        user.NormalizedEmail = normalized;
        user.EmailConfirmed = true;
        user.RotateSecurityStamp();
        await sessions.RevokeSessionsAsync(id, null, ct);
        await db.PasswordResetTokens.Where(t => t.UserId == id && t.UsedAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.UsedAtUtc, now), ct);
        db.Audit(clock, "user.email", id, null, recordId: id);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (db.IsUniqueViolation(ex))
        {
            throw Taken();
        }
        await tx.CommitAsync(ct);
        await NotifyAsync(previous, "Your sign-in email changed. Contact support immediately if you did not request this.");
        await NotifyOwnersAsync(owners, "email address");
    }

    private async Task<(string Email, string StaffId)[]> OwnersAsync(Guid id, CancellationToken ct)
    {
        var owners = await (from job in db.StaffEmployments.IgnoreQueryFilters()
                            where job.UserId == id && job.EndedAtUtc == null
                            join shop in db.Tenants on job.TenantId equals shop.Id
                            join owner in db.Users on shop.CreatedByUserId equals owner.Id
                            select new { owner.Email, job.StaffId }).ToListAsync(ct);
        return owners.Select(o => (o.Email, o.StaffId)).ToArray();
    }

    private async Task NotifyOwnersAsync((string Email, string StaffId)[] owners, string field)
    {
        foreach (var owner in owners)
        {
            await NotifyAsync(owner.Email, $"Staff member {owner.StaffId} updated their {field}. Review the staff profile for details.");
        }
    }

    private async Task NotifyAsync(string recipient, string message)
    {
        using var delivery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await SendAsync(recipient, "Account details changed", message, delivery.Token);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or OperationCanceledException or TimeoutException)
        {
            db.Audit(clock, "user.notice-failed", Id, null);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    private Task SendAsync(string recipient, string title, string message, CancellationToken ct) =>
        mail.SendAsync(BusinessMail.Create(recipient, title, message, "Open account", urls.Platform("/businesses"),
            policy.Settings.Name, policy.LogoUrl, contact: policy.Contact), ct);
}
