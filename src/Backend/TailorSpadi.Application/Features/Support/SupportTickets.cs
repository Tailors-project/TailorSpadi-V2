using System.Net;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Identity;
using static TailorSpadi.Application.Features.Support.SupportAccess;

namespace TailorSpadi.Application.Features.Support;

public sealed record NewTicket(string Category, string Description, string? Subject = null, byte[][]? Screenshots = null);
public sealed record PublicRequest(string Name, string Email, string Category, string Description, string? Business = null);
public sealed record TicketUpdate(string? Message, string? Status = null, Guid? Revision = null);
public sealed record PublicReply(string Token, string? Message = null);
public sealed record SupportMessage(string Sender, string Text, DateTime AtUtc);

public sealed class SupportTickets(IAppDbContext db, SupportAccess access, TimeProvider clock, ITokenService tokens,
    IEmailSender mail, IPublicUrlBuilder urls, IImageProcessor images, Tenants.PlatformPolicy policy)
{
    private static readonly string[] States = ["Open", "In Progress", "Awaiting Response", "Resolved", "Closed"];
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static string Text(string? value, int limit, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit || value.Contains('\0'))
        {
            throw Invalid($"Enter {name} using up to {limit} characters.");
        }
        return value.Trim();
    }

    private static void Append(SupportTicket ticket, string sender, string text, DateTime now)
    {
        var messages = JsonSerializer.Deserialize<List<SupportMessage>>(ticket.Conversation)!;
        messages.Add(new(sender, Text(text, 4000, "a message"), now));
        ticket.Conversation = JsonSerializer.Serialize(messages);
        ticket.UpdatedAtUtc = now;
        ticket.Revision = Guid.NewGuid();
    }

    private string Category(string value) => policy.Settings.Categories.Contains(value) ? value : throw Invalid("Choose a support category.");

    public async Task<object> Open(NewTicket input, CancellationToken ct)
    {
        Guid shop = await access.TicketShop(ct);
        var tenant = await db.Tenants.Where(t => t.Id == shop && t.CreatedByUserId == access.Actor)
            .Select(t => t.BusinessName).SingleAsync(ct);
        var owner = await db.Users.SingleAsync(u => u.Id == access.Actor, ct);
        var screenshots = input.Screenshots ?? [];
        if (screenshots.Length > 3 || screenshots.Any(s => s == null || s.Length == 0) || screenshots.Sum(s => s.Length) > 650000)
        {
            throw Invalid("Choose up to three screenshots totalling 650 KB or less.");
        }
        try
        {
            screenshots = screenshots.Select(s => images.ProcessGarmentPhoto(s).Content).ToArray();
        }
        catch (InvalidImageException)
        {
            throw Invalid("Use PNG, JPEG or WebP screenshots.");
        }
        var now = Now;
        var ticket = new SupportTicket
        {
            TenantId = shop, Business = tenant, Email = owner.Email, Contact = owner.FirstName + " " + owner.LastName,
            Category = Category(input.Category), Subject = Text(input.Subject, 120, "a subject"), Screenshots = screenshots,
            VerifiedAtUtc = now, CreatedAtUtc = now
        };
        Append(ticket, "Owner", input.Description, now);
        db.SupportTickets.Add(ticket);
        db.Audit(clock, "support.open", access.Actor, shop, ticket.Reference, ticket.Id);
        await db.SaveChangesAsync(ct);
        return new { ticket.Id, ticket.Reference };
    }

    private async Task<IQueryable<SupportTicket>> Visible(Guid? shop, CancellationToken ct)
    {
        var tickets = db.SupportTickets.Where(t => t.VerifiedAtUtc != null);
        if (access.Admin)
        {
            await access.RequireAdmin(ct);
            return shop.HasValue ? tickets.Where(t => t.TenantId == shop) : tickets;
        }
        Guid tenant = await access.TicketShop(ct);
        return tickets.Where(t => t.TenantId == tenant);
    }

    public async Task<object> List(Guid? shop, CancellationToken ct)
    {
        var tickets = await Visible(shop, ct);
        return await tickets.OrderByDescending(t => t.UpdatedAtUtc)
            .Select(t => new { t.Id, t.Reference, t.TenantId, t.Subject, t.Category, t.Status, t.Business, t.AwaitingSupport, t.UpdatedAtUtc })
            .ToListAsync(ct);
    }

    private static object Conversation(SupportTicket ticket) => new
    {
        ticket.Reference, ticket.TenantId, ticket.Subject, ticket.Status, ticket.Category, ticket.Contact, ticket.Business, ticket.Email,
        Messages = JsonSerializer.Deserialize<SupportMessage[]>(ticket.Conversation), ticket.Screenshots, ticket.Revision
    };

    public async Task<object> Read(Guid id, CancellationToken ct)
    {
        var tickets = await Visible(null, ct);
        return Conversation(await tickets.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw Denied());
    }

    public async Task<object> Update(Guid id, TicketUpdate input, CancellationToken ct)
    {
        var tickets = await Visible(null, ct);
        var ticket = await tickets.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw Denied();
        if (input.Revision.HasValue && input.Revision != ticket.Revision)
        {
            throw ProblemException.Conflict("support_changed", "The conversation changed. Check the latest message before sending.");
        }
        if (input.Status != null && (!access.Admin || !States.Contains(input.Status)))
        {
            throw Denied();
        }
        var now = Now;
        bool reply = !string.IsNullOrWhiteSpace(input.Message);
        if (!reply && (input.Status == null || input.Status == ticket.Status) && (!access.Admin || ticket.TenantId != null))
        {
            throw Invalid("Enter a reply or change the status.");
        }
        if (!access.Admin && ticket.Status == "Closed")
        {
            throw Invalid("This request is closed. Open a new request.");
        }
        if (reply)
        {
            Append(ticket, access.Admin ? "Support" : "Owner", input.Message!, now);
        }
        if (input.Status != null && input.Status != ticket.Status)
        {
            ticket.Status = input.Status;
            Append(ticket, "Status", input.Status, now);
        }
        ticket.AwaitingSupport = !access.Admin;
        var previousHash = ticket.TokenHash;
        var previousExpiry = ticket.TokenExpiresAtUtc;
        string? link = null;
        if (access.Admin && ticket.TenantId is Guid shop)
        {
            var tenant = await db.Tenants.Where(t => t.Id == shop).Select(t => new { t.Subdomain, t.CreatedByUserId, t.Status }).SingleAsync(ct);
            access.NotifyOwner(shop, tenant.CreatedByUserId, $"Support request {ticket.Reference} was updated.");
            link = tenant.Status == Domain.Tenancy.TenantStatus.Active ? urls.Tenant(tenant.Subdomain!, "/backoffice/support") : urls.Platform("/businesses");
        }
        else if (access.Admin)
        {
            ticket.Revision = Guid.NewGuid();
            link = IssueLink(ticket);
        }
        db.Audit(clock, "support.update", access.Actor, ticket.TenantId, ticket.Reference, ticket.Id);
        await access.Save(ct);
        // Once saved, delivery and recovery must finish even if the browser disconnects.
        using var delivery = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        bool sent = link == null || await Send(ticket.Email, "Support update " + ticket.Reference,
            ticket.TenantId == null && reply ? input.Message! : "Your request was updated. Status — " + ticket.Status,
            link, "View conversation", delivery.Token);
        if (!sent && ticket.TenantId == null)
        {
            // Keep the last working link and put the request back in the administrator queue.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await db.SupportTickets.Where(t => t.Id == ticket.Id && t.Revision == ticket.Revision)
                .ExecuteUpdateAsync(update => update.SetProperty(t => t.TokenHash, previousHash)
                    .SetProperty(t => t.TokenExpiresAtUtc, previousExpiry).SetProperty(t => t.AwaitingSupport, true)
                    .SetProperty(t => t.Revision, Guid.NewGuid()), recovery.Token);
        }
        return new { DeliveryFailed = !sent };
    }

    public async Task SubmitPublic(PublicRequest input, CancellationToken ct)
    {
        string email = Text(input.Email, 254, "an email address");
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email || email.Contains('\n') || email.Contains('\r'))
        {
            throw Invalid("Enter a valid email address.");
        }
        var now = Now;
        var since = now.AddHours(-1);
        var ticket = new SupportTicket
        {
            Contact = Text(input.Name, 100, "your full name"), Email = email, CreatedAtUtc = now,
            Business = string.IsNullOrWhiteSpace(input.Business) ? "" : Text(input.Business, 180, "a business name or address"),
            Category = Category(input.Category), Subject = input.Category
        };
        Append(ticket, "Requester", input.Description, now);
        // The same acknowledgement is used for every address, including throttled requests.
        if (await db.SupportTickets.CountAsync(t => t.TenantId == null && t.Email.ToLower() == email.ToLower()
                && t.CreatedAtUtc >= since, ct) >= 3)
        {
            return;
        }
        string link = IssueLink(ticket);
        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        await Send(email, $"Verify your {policy.Settings.Name} support request",
            "Confirm your email within 24 hours to send your request. Ignore this message if you did not request help.",
            link, "Verify email", ct);
    }

    private string IssueLink(SupportTicket ticket)
    {
        string raw = tokens.GenerateOpaqueToken();
        ticket.TokenHash = tokens.HashToken(raw);
        ticket.TokenExpiresAtUtc = Now.AddHours(24);
        return urls.Platform("/support#token=" + Uri.EscapeDataString(raw));
    }

    public async Task<object> PublicConversation(PublicReply input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Token) || input.Token.Length > 256)
        {
            throw Denied();
        }
        var now = Now;
        string hash = tokens.HashToken(input.Token);
        var ticket = await db.SupportTickets.SingleOrDefaultAsync(t => t.TenantId == null && t.TokenHash == hash &&
            t.TokenExpiresAtUtc > now, ct) ?? throw ProblemException.BadRequest("support_link", "This link has expired or was replaced. Use the latest email.");
        if (ticket.VerifiedAtUtc == null)
        {
            ticket.VerifiedAtUtc = now;
            ticket.UpdatedAtUtc = now;
            ticket.Revision = Guid.NewGuid();
            db.Audit(clock, "support.verified", null, null, ticket.Reference, ticket.Id);
            await access.Save(ct);
        }
        else if (input.Message != null)
        {
            if (ticket.Status == "Closed")
            {
                throw Invalid("This request is closed.");
            }
            Append(ticket, "Requester", input.Message, now);
            ticket.AwaitingSupport = true;
            await access.Save(ct);
        }
        return Conversation(ticket);
    }

    private async Task<bool> Send(string email, string subject, string text, string link, string action, CancellationToken ct)
    {
        string html = $"""
            <!doctype html><html lang="en"><head><meta name="viewport" content="width=device-width,initial-scale=1"></head>
            <body style="font:16px/1.6 Arial,sans-serif;color:#164a41"><main style="max-width:540px;margin:auto;padding:24px">
            {BusinessMail.Header(policy)}<h1>{WebUtility.HtmlEncode(subject)}</h1><p style="white-space:pre-wrap">{WebUtility.HtmlEncode(text)}</p>
            <p><a style="display:inline-block;background:#164a41;color:white;padding:12px 18px" href="{WebUtility.HtmlEncode(link)}">{action}</a></p>
            <p>For your privacy, do not forward this link.</p></main></body></html>
            """;
        try
        {
            await mail.SendAsync(new(email, subject, $"{text}\n\n{action}\n{link}", html), ct);
            return mail.IsConfigured;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or FormatException)
        {
            return false;
        }
    }
}
