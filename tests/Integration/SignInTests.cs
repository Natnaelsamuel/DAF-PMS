using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using DafPms.Modules.Platform;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public sealed partial class SignInTests : IAsyncLifetime
{
    private const string Prefix = "/api/v1/auth/";
    private readonly SignInDatabase _site = new();
    private readonly string _email = Email();
    private readonly string _password = Password();
    private HttpClient _client = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Password() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "aA1!";
    private static string Email() => $"{Guid.NewGuid():N}@example.invalid";

    public async ValueTask InitializeAsync()
    {
        await _site.PrepareAsync(Ct);
        _client = _site.CreateClient();
    }

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task BootstrapIsOneTimeAndRequiresCodeThenANewPassword()
    {
        Assert.False(await BootstrapAsync(_email, ""));
        Assert.True(await BootstrapAsync(_email, _password));
        Assert.False(await BootstrapAsync(Email(), Password()));
        await LoginAsync(expected: 401);
        await PostAsync("verify-email", new { email = _email, code = Guid.NewGuid() }, 400);
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 400);
        var temporary = await LoginAsync();
        Assert.True(temporary.MustChangePassword);
        await HealthAsync(temporary, 403);
        await GetAsync("memberships", temporary, 403);
        await GetAsync("me", temporary, 403);
        await PostAsync("change-password", new { currentPassword = _password, newPassword = _password },
            400, temporary);
        var next = Password();
        await PostAsync("change-password", new { currentPassword = _password, newPassword = next }, 204, temporary);
        await HealthAsync(temporary, 401);
        await PostAsync("refresh", new { temporary.RefreshToken }, 401);
        await LoginAsync(expected: 401);
        var changed = await LoginAsync(password: next);
        Assert.False(changed.MustChangePassword);
        await HealthAsync(changed, 200);
        await GetAsync("memberships", changed, 403);
        var profile = await ProfileAsync(changed);
        Assert.True(profile.PlatformStaff);
        Assert.Empty(profile.Companies);
        Assert.Null(profile.ActiveCompany);
        Assert.Contains(Permissions.Health, profile.Permissions);
        await using var db = _site.Open();
        Assert.False(await db.Grants.AnyAsync(Ct));
    }

    [Fact]
    public async Task RecoveryDoesNotRevealAccountsAndRotatesAllSessions()
    {
        await RegisterAsync(_email, _password);
        var first = await LoginAsync();
        var second = await LoginAsync();
        var missing = await PostAsync("forgot-password", new { email = Email() }, 202);
        Assert.Equal(0, _site.Deliveries);
        var known = await PostAsync("forgot-password", new { email = _email }, 202);
        Assert.Equal(await missing.Content.ReadAsStringAsync(Ct), await known.Content.ReadAsStringAsync(Ct));
        var reset = new { email = _email, code = _site.Code, newPassword = Password() };
        await PostAsync("verify-email", reset, 400);
        await PostAsync("reset-password", reset, 204);
        await PostAsync("reset-password", reset, 400);
        await HealthAsync(first, 401);
        await PostAsync("refresh", new { second.RefreshToken }, 401);
        await LoginAsync(expected: 401);
        await LoginAsync(password: reset.newPassword);
    }

    [Fact]
    public async Task RefreshRotatesAndReplayRevokesOnlyItsFamily()
    {
        await RegisterAsync(_email, _password);
        var first = await LoginAsync();
        var separate = await LoginAsync();
        await using var db = _site.Open();
        Assert.False(await db.Sessions.AnyAsync(x => x.RefreshHash == first.RefreshToken ||
            x.AccessHash == first.AccessToken, Ct));
        _site.Clock.Advance(TimeSpan.FromMinutes(11));
        await HealthAsync(first, 401);
        var rotated = await ReadAsync(await PostAsync("refresh", new { first.RefreshToken }, 200));
        await HealthAsync(rotated, 403);
        await PostAsync("refresh", new { first.RefreshToken }, 401);
        await HealthAsync(rotated, 401);
        await PostAsync("refresh", new { rotated.RefreshToken }, 401);
        var other = await ReadAsync(await PostAsync("refresh", new { separate.RefreshToken }, 200));
        await PostAsync("logout", new { }, 204, other);
        await HealthAsync(other, 401);
        await PostAsync("refresh", new { other.RefreshToken }, 401);
    }

    [Fact]
    public async Task ProfileShowsOnlyMyActiveMembershipsAndPermissionsForTheSelectedCompany()
    {
        await GetAsync("me", null, 401);
        var owner = await RegisterAsync(_email, _password);
        var member = await AddMemberAsync(owner);
        await AddMemberAsync(await RegisterAsync(Email(), Password()));
        await AddRoleAsync(member, "Reader", Permissions.ReadUsers);
        var unscoped = await LoginAsync();
        await GetAsync("me?page=0", unscoped, 400);
        var profile = await ProfileAsync(unscoped);
        Assert.Equal(_email, profile.Email);
        Assert.False(profile.PlatformStaff);
        Assert.Null(profile.ActiveCompany);
        Assert.DoesNotContain(Permissions.ReadUsers, profile.Permissions);
        Assert.Equal(new CompanyChoice(member.Id, "Fixture"), Assert.Single(profile.Companies));
        Assert.False(profile.HasMore);
        var scoped = await LoginAsync(membershipId: member.Id);
        var next = await ProfileAsync(scoped, 2);
        Assert.Empty(next.Companies);
        Assert.Equal(profile.Companies[0], next.ActiveCompany);
        Assert.Contains(Permissions.ReadUsers, next.Permissions);
        Assert.DoesNotContain(Permissions.ReadStaffUsers, next.Permissions);
    }

    private async Task<SessionView> ProfileAsync(Credentials token, int page = 1)
    {
        var response = await GetAsync($"me?page={page}", token, 200);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<SessionView>(Ct))!;
    }

    private Task<bool> BootstrapAsync(string email, string password) =>
        _site.Services.BootstrapAdministratorAsync(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Bootstrap:Email"] = email, ["Bootstrap:Password"] = password })
            .Build(), Ct);

    private async Task<Guid> RegisterAsync(string email, string password, bool verified = true, bool staff = false)
    {
        await using var scope = _site.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var account = Account.Register(email, platformStaff: staff);
        account.EmailConfirmed = verified;
        Assert.True((await users.CreateAsync(account, password)).Succeeded);
        await scope.ServiceProvider.GetRequiredService<IdentityDatabase>().SaveChangesAsync(Ct);
        return account.Id;
    }

    private async Task<Credentials> LoginAsync(string? password = null, Guid? membershipId = null, int expected = 200)
    {
        var response = await PostAsync("login", new { email = _email.ToUpperInvariant(),
            password = password ?? _password, membershipId }, expected);
        return expected == 200 ? await ReadAsync(response) : null!;
    }

    private static async Task<Credentials> ReadAsync(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<Credentials>(Ct))!;
    }

    private Task<HttpResponseMessage> PostAsync(string path, object body, int expected, Credentials? token = null) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, Prefix + path) { Content = JsonContent.Create(body) },
            token, expected);

    private Task<HttpResponseMessage> GetAsync(string path, Credentials? token, int expected) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, Prefix + path), token, expected);

    private Task<HttpResponseMessage> HealthAsync(Credentials token, int expected) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, "/health"), token, expected);

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, Credentials? token, int expected)
    {
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        }
        var response = await _client.SendAsync(request, Ct);
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        if (expected >= 400)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(Ct));
            Assert.True(problem.TryGetProperty("code", out _));
        }
        return response;
    }
}
