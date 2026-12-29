using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DafPms.Integration;

public class HealthTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task AnonymousRequestsReturnProblemDetails()
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken));
        Assert.Equal("authentication_required", body.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("platform.health.read", 200)]
    [InlineData("platform.health.write", 403)]
    public async Task ChecksPermissionOnTheEndpoint(string permission, int expected)
    {
        var result = await _factory.Server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = "/health";
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("permission", permission)], "integration"));
        }, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Response.StatusCode);
        using var body = await JsonDocument.ParseAsync(result.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken);
        if (expected == 200)
        {
            Assert.Equal("healthy", body.RootElement.GetProperty("status").GetString());
        }
        else
        {
            Assert.Equal("permission_denied", body.RootElement.GetProperty("code").GetString());
        }
    }
}
