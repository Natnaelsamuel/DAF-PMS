using System.Security.Claims;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public class PermissionTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PermissionTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task EveryRouteHasARegisteredPermissionOrIsExplicitlyReviewed()
    {
        var anonymous = new HashSet<string>(StringComparer.Ordinal)
        {
            "POST /api/v1/auth/login", "POST /api/v1/auth/refresh",
            "POST /api/v1/auth/start-registration", "POST /api/v1/auth/complete-registration",
            "POST /api/v1/auth/request-verification", "POST /api/v1/auth/verify-email",
            "POST /api/v1/auth/forgot-password", "POST /api/v1/auth/reset-password"
        };
        var routes = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var provider = _factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        Assert.NotEmpty(routes);
        foreach (var endpoint in routes)
        {
            var route = Assert.IsAssignableFrom<RouteEndpoint>(endpoint);
            var metadata = endpoint.Metadata;
            var policies = metadata.GetOrderedMetadata<IAuthorizeData>();
            if (metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                Assert.Empty(policies);
                var method = Assert.Single(metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
                var name = $"{method} {route.RoutePattern.RawText}";
                Assert.True(anonymous.Remove(name), $"Unreviewed anonymous route: {name}");
                continue;
            }

            Assert.True(policies.Count > 0, $"Missing permission: {route.RoutePattern.RawText}");
            foreach (var data in policies)
            {
                Assert.NotNull(data.Policy);
                Assert.Contains(data.Policy, Permissions.All.AsEnumerable());
                var policy = await provider.GetPolicyAsync(data.Policy);
                Assert.NotNull(policy);
                Assert.Contains(policy.Requirements, requirement => requirement is DenyAnonymousAuthorizationRequirement);
                Assert.Contains(policy.Requirements, requirement => requirement is ClaimsAuthorizationRequirement claim
                    && claim.ClaimType == "permission" && claim.AllowedValues!.SequenceEqual([data.Policy]));
            }
        }
        Assert.Empty(anonymous);
        Assert.All(Permissions.All, code => Assert.Matches("^[a-z]+[.][a-z]+[.][a-z]+$", code));
    }

    [Fact]
    public async Task FallbackDeniesEvenAnAuthenticatedUserWithEveryPermission()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var fallback = await provider.GetFallbackPolicyAsync();
        Assert.NotNull(fallback);
        var claims = Permissions.All.Select(code => new Claim("permission", code));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "integration"));
        var auth = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        Assert.False((await auth.AuthorizeAsync(user, null, fallback)).Succeeded);
    }
}
