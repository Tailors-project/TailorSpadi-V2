using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Options;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Identity;

public sealed record ForgotPasswordCommand(string Email) : ICommand<Unit>;

public sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator()
    {
        RuleFor(command => command.Email).NotEmpty().MaximumLength(254);
    }
}

/// <summary>
/// Issues a single-use reset link by email. The outcome is identical whether or not the account exists,
/// so the endpoint cannot be used to discover registered emails.
/// </summary>
public sealed class ForgotPasswordHandler(
    IAppDbContext db,
    ITenantContext tenantContext,
    ITokenService tokens,
    IEmailSender email, Features.Tenants.PlatformPolicy policy,
    IPublicUrlBuilder urls,
    IOptions<AuthOptions> authOptions,
    TimeProvider clock) : ICommandHandler<ForgotPasswordCommand, Unit>
{
    public async ValueTask<Unit> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        string normalized = User.NormalizeEmail(command.Email);
        User? user = await db.Users.FirstOrDefaultAsync(
            candidate => candidate.NormalizedEmail == normalized && candidate.IsActive && !candidate.IsPlatformAdmin,
            cancellationToken);
        if (user is null)
        {
            return Unit.Value;
        }

        DateTime now = clock.GetUtcNow().UtcDateTime;
        string raw = tokens.GenerateOpaqueToken();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokens.HashToken(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(authOptions.Value.ResetTokenMinutes)
        });
        db.Audit(clock, "password.reset-requested", user.Id, tenantContext.TenantId);
        await db.SaveChangesAsync(cancellationToken);

        string path = "/reset-password?token=" + Uri.EscapeDataString(raw);
        string link = tenantContext.Tenant is { } tenant ? urls.Tenant(tenant.Subdomain, path) : urls.Platform(path);
        await email.SendAsync(
            BusinessMail.Create(user.Email, $"Reset your {policy.Settings.Name} password",
                $"This one-time link expires in {authOptions.Value.ResetTokenMinutes} minutes. Ignore it if you did not request a reset.",
                "Choose a new password", link, policy.Settings.Name, policy.LogoUrl, contact: policy.Contact),
            cancellationToken);
        return Unit.Value;
    }
}
