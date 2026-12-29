namespace TailorSpadi.Application.Abstractions;

public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null);

public interface IEmailSender
{
    bool IsConfigured => true;
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
