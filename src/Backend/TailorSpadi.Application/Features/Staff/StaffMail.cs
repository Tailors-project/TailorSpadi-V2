using System.Net;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Staff;

internal static class StaffMail
{
    public static string Link(IPublicUrlBuilder urls, StaffInvitation invite) =>
        urls.Platform($"/businesses#invite={invite.LinkId}");

    public static EmailMessage Create(Time.BusinessTime time, IPublicUrlBuilder urls, Tenant shop, StaffInvitation invite, string? code = null)
    {
        string title = code == null ? "Staff invitation" : "Verify your staff invitation";
        string subject = $"{title} from {shop.BusinessName}".ReplaceLineEndings(" ");
        string summary = code == null
            ? $"You have been invited to join {shop.BusinessName}. Sign in or register with this email address."
            : "Use this code in your personal account within 10 minutes. Never share it with anyone.";
        string roles = string.Join(", ", invite.Roles);
        string details = $"{invite.EmploymentType} · {roles}";
        string link = Link(urls, invite);
        string action = code ?? link;
        string message = code == null ? invite.Message : "";
        string expiry = $"Invitation expires {time.ToLocalTime(invite.ExpiresAtUtc):dd MMM yyyy HH:mm zzz}.";
        return Render(urls, shop, invite.Email, title, subject, summary, details, message, action, expiry, code, "Review invitation");
    }

    public static EmailMessage Offer(Time.BusinessTime time, IPublicUrlBuilder urls, Tenant shop, string email, EmploymentOffer offer) =>
        Render(urls, shop, email, "Employment offer", $"Employment offer from {shop.BusinessName}".ReplaceLineEndings(" "),
            "Your training is complete. Accept or decline in My Business Membership. Employment starts on acceptance.",
            $"{offer.EmploymentType} · {string.Join(", ", offer.Roles)} · Earliest start: {time.ToLocalTime(offer.OfferedAtUtc):dd MMM yyyy}", "Declining or allowing this offer to expire ends your membership.",
            urls.Platform("/businesses"), $"Offer expires {time.ToLocalTime(offer.ExpiresAtUtc):dd MMM yyyy HH:mm zzz}.", null, "Review offer");

    private static EmailMessage Render(IPublicUrlBuilder urls, Tenant shop, string email, string title, string subject,
        string summary, string details, string message, string action, string expiry, string? code, string label)
    {
        string text = $"{shop.BusinessName}\n{summary}\n{details}\n{message}\n{action}\n{expiry}\n{shop.Email}";
        static string Encode(string value) => WebUtility.HtmlEncode(value);
        string logo = shop.LogoStorageKey == null ? "" :
            $"<img alt=\"\" width=\"64\" src=\"{Encode(urls.Tenant(shop.Subdomain!, "/api/tenant/current/logo"))}\">";
        string button = code == null
            ? $"<a href=\"{Encode(action)}\" style=\"display:inline-block;padding:14px;background:#164a41;color:white;border-radius:6px\">{label}</a>"
            : $"<strong style=\"font-size:26px;letter-spacing:3px\">{Encode(code)}</strong>";
        string html = $"""
            <!doctype html><html lang="en"><head><meta name="viewport" content="width=device-width,initial-scale=1"></head>
            <body style="margin:0;background:#f6f6f3;color:#193532;font:16px/1.5 Arial,sans-serif">
            <main style="max-width:540px;margin:auto;padding:24px;background:white;border-top:6px solid {Encode(shop.PrimaryColor)}">
            {logo}<div><strong>{Encode(shop.BusinessName)}</strong></div>
            <h1 style="font-size:24px">{title}</h1><p>{Encode(summary)}</p>
            <p><strong>Employment</strong><br>{Encode(details)}</p><p>{Encode(message)}</p>
            {button}<p>{expiry}</p><hr><p>Questions? Contact {Encode(shop.Email)}</p>
            </main></body></html>
            """;
        return new(email, subject, text, html);
    }
}
