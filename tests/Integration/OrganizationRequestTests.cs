using System.Security.Claims;
using DafPms.Host;
using DafPms.Shared;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public partial class OrganizationIsolationTests
{
    [Fact]
    public async Task ScopedLookupHidesForeignRecordsAndRequiresPermission()
    {
        // TestServer only. No business endpoints or sign-in mechanism are added to Host.
        const string permission = "probe.record.read";
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddOrganizationScopes();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddAuthorizationBuilder().AddPolicy(permission,
            policy => policy.RequireAuthenticatedUser().RequireClaim("permission", permission));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseOrganizationScope();
        app.UseAuthorization();
        app.MapGet("/records/{id:guid}", LookupAsync).RequireAuthorization(permission);
        await app.StartAsync(Cancellation);

        Assert.Equal(200, await StatusAsync(_store.FirstChild, true));
        Assert.Equal(403, await StatusAsync(_store.FirstChild, false));
        Assert.Equal(404, await StatusAsync(_store.SecondChild, true));
        Assert.Equal(404, await StatusAsync(Guid.NewGuid(), true));

        async Task<int> StatusAsync(Guid id, bool permitted)
        {
            var identity = new ClaimsIdentity(
            [
                new Claim("sub", Guid.NewGuid().ToString()),
                new Claim("organization_id", _store.First.ToString())
            ], "integration");
            if (permitted)
            {
                identity.AddClaim(new Claim("permission", permission));
            }

            var response = await app.GetTestServer().SendAsync(context =>
            {
                context.User = new ClaimsPrincipal(identity);
                context.Request.Method = "GET";
                context.Request.Path = $"/records/{id}";
                context.Request.Headers["X-Organization-Id"] = _store.Second.ToString();
                context.Request.QueryString = new QueryString($"?organizationId={_store.Second}");
            }, Cancellation);
            return response.Response.StatusCode;
        }
    }

    private async Task<Results<Ok<Guid>, ProblemHttpResult>> LookupAsync(
        Guid id, ICurrentContext current, CancellationToken cancellation)
    {
        await using var db = _store.Open(current);
        return await db.Set<ProbeChild>().AnyAsync(row => row.Id == id, cancellation)
            ? TypedResults.Ok(id)
            : TypedResults.Problem(statusCode: 404, extensions: new Dictionary<string, object?> { ["code"] = "not_found" });
    }
}
