using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Options;

namespace TailorSpadi.Api.Endpoints;

internal static class GuestCartCookie
{
    private static bool UsesSecureCookies(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value.CookieSecure;

    // The host prefix also prevents a sibling shop from setting this cookie on the parent domain.
    private static string Name(HttpContext http) => UsesSecureCookies(http) ? "__Host-ts_guest_cart" : "ts_guest_cart";

    public static string? ReadHash(HttpContext http, bool issue = false)
    {
        // A failed bearer token must not silently turn a customer mutation into a guest mutation.
        if (http.Request.Headers.Authorization.Count > 0 && http.User.Identity?.IsAuthenticated != true)
        {
            throw ProblemException.Unauthorized("invalid_session", "Sign in again to continue.");
        }

        http.Request.Cookies.TryGetValue(Name(http), out string? token);
        if (token is not { Length: 64 } || !token.All(char.IsAsciiHexDigit))
        {
            if (!issue || http.User.Identity?.IsAuthenticated == true)
            {
                return null;
            }

            token = Renew(http);
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }

    public static void Clear(HttpContext http) => http.Response.Cookies.Delete(Name(http), Options(http));

    public static string Renew(HttpContext http)
    {
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        http.Response.Cookies.Append(Name(http), token, Options(http));
        return token;
    }

    private static CookieOptions Options(HttpContext http) => new()
    {
        HttpOnly = true,
        Secure = UsesSecureCookies(http),
        SameSite = SameSiteMode.Strict,
        Path = UsesSecureCookies(http) ? "/" : "/api/cart",
        MaxAge = TimeSpan.FromDays(90),
        IsEssential = true
    };
}
