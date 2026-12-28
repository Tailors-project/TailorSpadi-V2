using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Infrastructure.Email;

public sealed class SmtpEmailSender(IConfiguration configuration, IHostEnvironment environment) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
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
