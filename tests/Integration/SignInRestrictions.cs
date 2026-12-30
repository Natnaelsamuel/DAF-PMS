using System.Net.Http.Json;
using System.Text.Json;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    [Fact]
    public async Task VerificationHasNoImplicitRoleOrMembership()
    {
        await RegisterAsync(_email, _password, verified: false);
        await PostAsync("forgot-password", new { email = _email }, 202);
        Assert.Equal(0, _site.Deliveries);
        await PostAsync("request-verification", new { email = _email }, 202);
        var old = _site.Code;
        await PostAsync("request-verification", new { email = _email }, 202);
        await PostAsync("verify-email", new { email = _email, code = old }, 400);
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        var token = await LoginAsync();
        await HealthAsync(token, 403);
        var result = await GetAsync("memberships", token, 200);
        Assert.Empty((await result.Content.ReadFromJsonAsync<Guid[]>(Ct))!);
        await using var scope = _site.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var duplicate = Account.Register(_email.ToUpperInvariant());
        Assert.False((await users.CreateAsync(duplicate, Password())).Succeeded);
    }

    [Fact]
    public async Task OnlyTheAccountsOwnGrantCanSelectAnOrganization()
    {
        var owner = await RegisterAsync(_email, _password);
        var other = await RegisterAsync(Email(), Password());
        await using var db = _site.Open();
        var first = new LoginGrant(owner, Guid.NewGuid());
        var second = new LoginGrant(owner, Guid.NewGuid());
        var foreign = new LoginGrant(other, first.OrganizationId);
        db.Grants.AddRange(first, second, foreign);
        await db.SaveChangesAsync(Ct);

        var unscoped = await LoginAsync();
        var result = await GetAsync("memberships", unscoped, 200);
        Assert.Equal(new[] { first.Id, second.Id }.Order(), (await result.Content.ReadFromJsonAsync<Guid[]>(Ct))!.Order());
        await GetAsync("memberships?page=0", unscoped, 400);
        await LoginAsync(membershipId: foreign.Id, expected: 401);
        await LoginAsync(membershipId: first.OrganizationId, expected: 401);

        await using var scope = _site.Services.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessions>();
        Assert.Null((await sessions.AuthenticateAsync(unscoped.AccessToken, Ct))!.OrganizationId);
        foreach (var grant in new[] { first, second })
        {
            var token = await LoginAsync(membershipId: grant.Id);
            var principal = await sessions.AuthenticateAsync(token.AccessToken, Ct);
            Assert.Equal(grant.OrganizationId, principal!.OrganizationId);
            Assert.False(principal.PlatformAdministrator);
        }
    }

    [Fact]
    public async Task RoleChangeAndDisableInvalidateEverySession()
    {
        await RegisterAsync(_email, _password);
        var first = await LoginAsync();
        var second = await LoginAsync();
        await using var db = _site.Open();
        var account = await db.Users.SingleAsync(Ct);
        account.RolesChanged();
        await db.SaveChangesAsync(Ct);
        await HealthAsync(first, 401);
        await PostAsync("refresh", new { second.RefreshToken }, 401);
        var third = await LoginAsync();
        account.Disable();
        await db.SaveChangesAsync(Ct);
        await HealthAsync(third, 401);
        await PostAsync("refresh", new { third.RefreshToken }, 401);
        await LoginAsync(expected: 401);
        await PostAsync("forgot-password", new { email = _email }, 202);
        Assert.Equal(0, _site.Deliveries);
    }

    [Fact]
    public async Task FailedLoginLocksAccountAndHasSameResponseAsUnknownEmail()
    {
        await RegisterAsync(_email, _password);
        var unknown = await PostAsync("login", new { email = Email(), password = _password }, 401);
        var problem = await unknown.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("invalid_credentials", problem.GetProperty("code").GetString());
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(password: Password(), expected: 401);
        }
        var locked = await PostAsync("login", new { email = _email, password = _password }, 401);
        Assert.Equal("invalid_credentials", (await locked.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("code").GetString());
        await using var db = _site.Open();
        Assert.True((await db.Users.SingleAsync(Ct)).LockoutEnd > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task AttemptLimitAndTimeoutInvalidateCodesAndRefreshHasAnAbsoluteDeadline()
    {
        await RegisterAsync(_email, _password);
        var token = await LoginAsync();
        await PostAsync("forgot-password", new { email = _email }, 202);
        for (var i = 0; i < 5; i++)
        {
            await ResetAsync(Guid.NewGuid().ToString());
        }
        await ResetAsync(_site.Code);
        await PostAsync("forgot-password", new { email = _email }, 202);
        _site.Clock.Advance(TimeSpan.FromMinutes(15));
        await ResetAsync(_site.Code);
        var updated = await ReadAsync(await PostAsync("refresh", new { token.RefreshToken }, 200));
        Assert.Equal(token.RefreshUntil, updated.RefreshUntil);
        _site.Clock.Advance(TimeSpan.FromDays(7));
        await PostAsync("refresh", new { updated.RefreshToken }, 401);

        Task ResetAsync(string? code) =>
            PostAsync("reset-password", new { email = _email, code, newPassword = Password() }, 400);
    }

    [Fact]
    public async Task ProtectedRoutesAndRateLimitRejectAnonymousAbuse()
    {
        await GetAsync("memberships", null, 401);
        await PostAsync("logout", new { }, 401);
        await PostAsync("change-password", new { }, 401);
        for (var i = 0; i < 17; i++)
        {
            await PostAsync("forgot-password", new { }, 202);
        }
        var limited = await PostAsync("forgot-password", new { }, 429);
        var body = await limited.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("rate_limited", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DatabaseArbitratesCompetingBootstrapAndSessionUpdates()
    {
        Assert.True(await BootstrapAsync(_email, _password));
        await using var stale = _site.Open();
        var second = Account.Register(Email(), bootstrap: true);
        second.NormalizedEmail = second.Email!.ToUpperInvariant();
        stale.Users.Add(second);
        await Assert.ThrowsAsync<DbUpdateException>(() => stale.SaveChangesAsync(Ct));
        stale.ChangeTracker.Clear();

        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        var token = await LoginAsync();
        var staleSession = await stale.Sessions.SingleAsync(Ct);
        await PostAsync("refresh", new { token.RefreshToken }, 200);
        staleSession.Revoke(_site.Clock.GetUtcNow());
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync(Ct));
    }
}
