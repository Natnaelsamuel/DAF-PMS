using System.Net.Http.Json;
using System.Text.Json;
using DafPms.Modules.Platform.Features;
using Microsoft.Net.Http.Headers;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    [Fact]
    public async Task BrowserRestoresTheSameCompanyAndRotatesWithoutPuttingRefreshTokensInJson()
    {
        var grant = await AddMemberAsync(await RegisterAsync(_email, _password));
        var login = await BrowserAsync("login", new { email = _email, password = _password, membershipId = grant.Id }, 200);
        var first = await BrowserResponseAsync(login);
        var current = await ProfileAsync(first.Access);
        Assert.Equal(grant.Id, current.ActiveCompany!.MembershipId);
        _site.Clock.Advance(TimeSpan.FromMinutes(11));
        await GetAsync("me", first.Access, 401);

        var restored = await BrowserResponseAsync(await BrowserAsync("refresh", new { }, 200, first.Cookie));
        Assert.Equal(first.Id, restored.Id);
        Assert.NotEqual(first.Cookie, restored.Cookie);
        Assert.Equal(first.Expires, restored.Expires);
        Assert.Equal(current.ActiveCompany, (await ProfileAsync(restored.Access)).ActiveCompany);
        var logout = await BrowserAsync("logout", new { }, 204, restored.Cookie, restored.Access);
        AssertDeleted(logout);
        await GetAsync("me", restored.Access, 401);
        AssertDeleted(await BrowserAsync("refresh", new { }, 401, restored.Cookie));
    }

    [Fact]
    public async Task BrowserModeRequiresSameOriginAndCannotImportBodyTokensOrExportTheCookie()
    {
        await RegisterAsync(_email, _password);
        var body = new { email = _email, password = _password };
        await BrowserAsync("login", body, 403, origin: "https://other.invalid");
        await BrowserAsync("login", body, 403, site: "cross-site");
        var session = await BrowserResponseAsync(await BrowserAsync("login", body, 200));
        await BrowserAsync("refresh", new { }, 403, session.Cookie, origin: "null");
        await BrowserAsync("refresh", new { }, 403, session.Cookie, site: "same-site");
        await BrowserAsync("refresh", new { refreshToken = Guid.NewGuid().ToString() }, 400, session.Cookie);
        await BrowserAsync("refresh", new { }, 401, session.Cookie, browser: false);
        await BrowserAsync("refresh", new { }, 204);
        await BrowserAsync("logout", new { }, 403, session.Cookie, session.Access, site: "cross-site");
        var next = await BrowserResponseAsync(await BrowserAsync("refresh", new { }, 200, session.Cookie));
        await GetAsync("me", next.Access, 200);
        await BrowserAsync("refresh", new { }, 401, session.Cookie);
        await GetAsync("me", next.Access, 401);
    }

    [Fact]
    public async Task TemporaryBrowserSessionsStayRestrictedAcrossReloadAndEndAfterPasswordChange()
    {
        Assert.True(await BootstrapAsync(_email, _password));
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        var login = await BrowserAsync("login", new { email = _email, password = _password }, 200);
        var first = await BrowserResponseAsync(login);
        var restored = await BrowserResponseAsync(await BrowserAsync("refresh", new { }, 200, first.Cookie));
        Assert.True(restored.Access.MustChangePassword);
        await GetAsync("me", restored.Access, 403);
        var change = new { currentPassword = _password, newPassword = Password() };
        AssertDeleted(await BrowserAsync("change-password", change, 204, restored.Cookie, restored.Access));
        await BrowserAsync("refresh", new { }, 401, restored.Cookie);
    }

    private Task<HttpResponseMessage> BrowserAsync(string path, object body, int status, string? cookie = null,
        Credentials? access = null, string origin = "http://localhost", string site = "same-origin", bool browser = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Prefix + path) { Content = JsonContent.Create(body) };
        if (browser)
        {
            request.Headers.Add("X-DAF-Browser", "1");
        }
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Sec-Fetch-Site", site);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }
        return SendAsync(request, access, status);
    }

    private static async Task<(Credentials Access, string Cookie, Guid Id, DateTimeOffset? Expires)>
        BrowserResponseAsync(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.False(json.TryGetProperty("refreshToken", out _));
        var access = new Credentials(json.GetProperty("accessToken").GetString()!, "",
            json.GetProperty("accessUntil").GetDateTimeOffset(), default, json.GetProperty("mustChangePassword").GetBoolean());
        var header = SetCookieHeaderValue.Parse(Assert.Single(response.Headers.GetValues("Set-Cookie")));
        Assert.Equal("__Host-dafpms-refresh", header.Name.Value);
        Assert.True(header.Secure && header.HttpOnly);
        Assert.Equal(SameSiteMode.Strict, header.SameSite);
        Assert.Equal("/", header.Path.Value);
        Assert.False(header.Domain.HasValue);
        Assert.NotNull(header.Expires);
        return (access, $"{header.Name}={header.Value}", json.GetProperty("sessionId").GetGuid(), header.Expires);
    }

    private static void AssertDeleted(HttpResponseMessage response)
    {
        var header = SetCookieHeaderValue.Parse(Assert.Single(response.Headers.GetValues("Set-Cookie")));
        Assert.Equal("__Host-dafpms-refresh", header.Name.Value);
        Assert.True(header.Secure && header.HttpOnly);
        Assert.True(header.Expires <= DateTimeOffset.UnixEpoch);
    }
}
