using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DafPms.Integration;

public class HealthTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthTests(WebApplicationFactory<Program> factory)
    {
        using var local = LocalDatabaseTests.CreateConnection();
        var connectionString = local.ConnectionString;
        _factory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Platform", connectionString));
    }

    [Fact]
    public async Task AnonymousRequestsReturnProblemDetailsWithSecurityHeadersAndTraceId()
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken));
        Assert.Equal("authentication_required", body.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
    }

    [Theory]
    [InlineData("/health", "platform.health.read", 200, "healthy")]
    [InlineData("/health", "platform.health.write", 403, null)]
    [InlineData("/ready", "platform.health.read", 200, "ready")]
    [InlineData("/ready", "platform.health.write", 403, null)]
    public async Task ChecksPermissionOnHealthAndReadyEndpoints(
        string path, string permission, int expected, string? expectedStatus)
    {
        var result = await _factory.Server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = path;
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("permission", permission)], "integration"));
        }, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Response.StatusCode);
        using var body = await JsonDocument.ParseAsync(result.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken);
        if (expected == 200)
        {
            Assert.Equal(expectedStatus, body.RootElement.GetProperty("status").GetString());
        }
        else
        {
            Assert.Equal("permission_denied", body.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task StrictCorsAllowsConfiguredOriginAndRejectsUnknownOrigin()
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });

        using var allowed = new HttpRequestMessage(HttpMethod.Options, "/health");
        allowed.Headers.Add("Origin", "http://localhost:4200");
        allowed.Headers.Add("Access-Control-Request-Method", "GET");
        using var allowedResponse = await client.SendAsync(allowed, TestContext.Current.CancellationToken);
        Assert.Equal("http://localhost:4200",
            allowedResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var blocked = new HttpRequestMessage(HttpMethod.Options, "/health");
        blocked.Headers.Add("Origin", "https://evil.example");
        blocked.Headers.Add("Access-Control-Request-Method", "GET");
        using var blockedResponse = await client.SendAsync(blocked, TestContext.Current.CancellationToken);
        Assert.False(blockedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task ReadinessHandlesDatabaseOutageDuringAuthentication()
    {
        await using var broken = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Platform",
                "Server=127.0.0.1,1;Database=dafpms;Integrated Security=True;Connect Timeout=1;Encrypt=True;TrustServerCertificate=True"));
        using var client = broken.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/ready");
        request.Headers.Authorization = new("Bearer", Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("SqlException", json);
        using var body = JsonDocument.Parse(json);
        Assert.Equal("service_unavailable", body.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task ReadyReturns503ProblemDetailsWhenDatabaseCannotConnect()
    {
        await using var broken = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Platform",
                "Server=127.0.0.1,1;Database=dafpms;Integrated Security=True;Connect Timeout=1;Encrypt=True;TrustServerCertificate=True"));

        var result = await broken.Server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = "/ready";
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("permission", "platform.health.read")], "integration"));
        }, TestContext.Current.CancellationToken);

        Assert.Equal(503, result.Response.StatusCode);
        using var body = await JsonDocument.ParseAsync(result.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("service_unavailable", body.RootElement.GetProperty("code").GetString());
    }
}
