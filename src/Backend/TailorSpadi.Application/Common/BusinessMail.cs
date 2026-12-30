using System.Net;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Application.Common;

public static class BusinessMail
{
    public static string Header(Features.Tenants.PlatformPolicy policy)
    {
        var logo = policy.LogoUrl == null ? "" : $"<img width=\"56\" alt=\"\" src=\"{policy.LogoUrl}\">";
        return $"{logo}<strong>{WebUtility.HtmlEncode(policy.Settings.Name)}</strong><p>{WebUtility.HtmlEncode(policy.Contact)}</p>";
    }

    public static EmailMessage Create(string recipient, string title, string message, string action, string link,
        string name = "TailorSpadi", string? logo = null, string? color = null, string? contact = null,
        string? preferences = null, string? business = null)
    {
        static string Encode(string? text) => WebUtility.HtmlEncode(text ?? "");
        string accent = color is { Length: 7 } && color.StartsWith('#') && color.Skip(1).All(char.IsAsciiHexDigit)
            ? color : "#164a41";
        string image = logo == null ? "" : $"<img width=\"64\" alt=\"{Encode(name)} logo\" src=\"{Encode(logo)}\">";
        string details = string.IsNullOrWhiteSpace(business) ? "" : $"Business · {business}";
        string footer = string.IsNullOrWhiteSpace(contact) ? name : $"Contact · {contact}";
        string optOut = preferences == null ? "" : $"<a href=\"{Encode(preferences)}\">Manage order emails</a>";
        string text = $"{name}\n{title}\n{message}\n{details}\n\n{action}\n{link}\n\n{footer}" +
            (preferences == null ? "" : $"\nManage order emails\n{preferences}");
        string html = $"""
            <!doctype html><html lang="en"><head><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0;background:#f6f7f6;font:16px/1.5 Arial,sans-serif;color:#173931">
            <main style="max-width:560px;margin:auto;padding:24px;background:white;border-top:6px solid {accent};overflow-wrap:anywhere">
            <header>{image}<div><strong>{Encode(name)}</strong></div></header>
            <h1 style="font-size:24px">{Encode(title)}</h1><p>{Encode(message)}</p><p>{Encode(details)}</p>
            <p><a style="display:inline-block;padding:12px 18px;background:#164a41;color:white"
                href="{Encode(link)}">{Encode(action)}</a></p>
            <footer style="border-top:1px solid #d6ddd9"><p>{Encode(footer)}</p>{optOut}</footer>
            </main></body></html>
            """;
        return new(recipient, $"{name} · {title}", text, html);
    }
}
