using System.Security.Claims;
using DafPms.Host;
using DafPms.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Unit;

public class OrganizationScopeTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();

    [Fact]
    public async Task AuthenticatedClaimsSetTheScopeAndRequestValuesAreIgnored()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, User.ToString()),
            new Claim("organization_id", Organization.ToString()),
            new Claim("permission", "property.unit.read")
        ], "unit"));
        var current = await RequestAsync(principal);
        Assert.Equal(User, current.UserId);
        Assert.Equal(Organization, current.OrganizationId);
        Assert.Equal("property.unit.read", Assert.Single(current.Permissions));
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("no_user")]
    [InlineData("missing")]
    [InlineData("invalid")]
    [InlineData("empty")]
    [InlineData("conflicting")]
    public async Task NoImplicitOrganizationEvenForAdministrators(string scenario)
    {
        var identity = new ClaimsIdentity(scenario == "anonymous" ? null : "unit");
        identity.AddClaim(new Claim(ClaimTypes.Role, "Admin"));
        if (scenario != "no_user")
        {
            identity.AddClaim(new Claim("sub", User.ToString()));
        }

        if (scenario != "missing")
        {
            var organization = scenario switch
            {
                "invalid" => "invalid",
                "empty" => Guid.Empty.ToString(),
                _ => Organization.ToString()
            };
            identity.AddClaim(new Claim("organization_id", organization));
        }

        if (scenario == "conflicting")
        {
            identity.AddClaim(new Claim("organization_id", Guid.NewGuid().ToString()));
        }

        var current = await RequestAsync(new ClaimsPrincipal(identity));
        Assert.Throws<InvalidOperationException>(() => current.OrganizationId);
        Assert.Empty(current.Permissions);
    }

    [Fact]
    public async Task JobsCannotStartWithAnEmptyOrganization()
    {
        await using var services = new ServiceCollection().AddOrganizationScopes().BuildServiceProvider();
        var jobs = services.GetRequiredService<OrganizationJobRunner>();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => jobs.RunAsync(
            Guid.Empty, (_, _) => throw new InvalidOperationException("Job should not start."),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentJobsUseIndependentScopes()
    {
        await using var services = new ServiceCollection().AddOrganizationScopes().BuildServiceProvider();
        var jobs = services.GetRequiredService<OrganizationJobRunner>();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = ids.Length;
        await Task.WhenAll(ids.Select(id => jobs.RunAsync(id, async (provider, token) =>
        {
            var current = provider.GetRequiredService<ICurrentContext>();
            if (Interlocked.Decrement(ref pending) == 0)
            {
                ready.SetResult();
            }

            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            Assert.Equal(id, current.OrganizationId);
            Assert.Null(current.UserId);
            Assert.Empty(current.Permissions);
        }, TestContext.Current.CancellationToken)));
    }

    private static async Task<ICurrentContext> RequestAsync(ClaimsPrincipal principal)
    {
        await using var services = new ServiceCollection().AddOrganizationScopes().BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var http = new DefaultHttpContext { User = principal, RequestServices = scope.ServiceProvider };
        http.Request.Headers["X-Organization-Id"] = Guid.NewGuid().ToString();
        http.Request.QueryString = new QueryString($"?organizationId={Guid.NewGuid()}");
        var app = new ApplicationBuilder(services);
        app.UseOrganizationScope();
        app.Run(_ => Task.CompletedTask);
        await app.Build()(http);
        return scope.ServiceProvider.GetRequiredService<ICurrentContext>();
    }
}
