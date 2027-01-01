using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Http;

namespace DafPms.Modules.Platform.Endpoints;

internal static class BrowserSession
{
    private const string Header = "X-DAF-Browser";
    private const string Cookie = "__Host-dafpms-refresh";

    // Only same-origin browser requests can opt in. Keep the custom header out of CORS.
    public static bool Requested(HttpRequest request) => request.Headers.ContainsKey(Header);

    public static bool IsSameOrigin(HttpRequest request) =>
        request.Headers[Header].ToString() == "1" &&
        request.Headers["Sec-Fetch-Site"].ToString() == "same-origin" &&
        (request.IsHttps || request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) &&
        string.Equals(request.Headers.Origin.ToString(), $"{request.Scheme}://{request.Host}",
            StringComparison.OrdinalIgnoreCase);

    private static CookieOptions Options(DateTimeOffset? expires = null) => new()
    {
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expires
    };

    public static string? Read(HttpRequest request) => request.Cookies[Cookie];

    public static void Clear(HttpContext context)
    {
        if (Requested(context.Request))
        {
            context.Response.Cookies.Delete(Cookie, Options());
        }
    }

    public static IResult Issue(HttpContext context, Credentials credentials)
    {
        context.Response.Cookies.Append(Cookie, credentials.RefreshToken, Options(credentials.RefreshUntil));
        return Results.Ok(new
        {
            credentials.AccessToken,
            credentials.AccessUntil,
            credentials.MustChangePassword,
            credentials.SessionId
        });
    }
}
