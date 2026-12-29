using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Infrastructure.Email;

public sealed class SmtpEmailSender(IConfiguration configuration, IHostEnvironment environment,
    IServiceScopeFactory scopes, TimeProvider clock) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await DeliverAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or FormatException)
        {
            // Record only the failure. Never copy message bodies, addresses or verification links into activity.
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            db.Audit(clock, "email.failed", null, null);
            await db.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    private async Task DeliverAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(configuration["Email:Host"], configuration.GetValue("Email:Port", 587))
        {
            EnableSsl = !(environment.IsDevelopment() && configuration["Email:Host"] == "mailpit")
        };
        if (configuration["Email:Username"] is { Length: > 0 } user)
        {
            client.Credentials = new NetworkCredential(user, configuration["Email:Password"]);
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(configuration["Email:From"] ?? throw new InvalidOperationException("Configure Email:From.")),
            Subject = message.Subject,
            Body = message.TextBody
        };
        if (message.HtmlBody is { } html)
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, System.Text.Encoding.UTF8, "text/html"));
        }
        mail.To.Add(new MailAddress(message.To));
        await client.SendMailAsync(mail, cancellationToken);
    }
}
