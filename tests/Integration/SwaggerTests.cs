using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DafPms.Integration;

public class SwaggerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SwaggerTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task DevelopmentServesInteractiveDocsWithBearerOnlyOnProtectedRoutes()
    {
        using var client = _factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        Assert.Contains("swagger-ui", await client.GetStringAsync("/swagger", ct));
        using var spec = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json", ct));
        var document = spec.RootElement;
        var bearer = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        var paths = document.GetProperty("paths");
        var auth = "/api/v1/auth/";
        foreach (var name in new[] { "login", "refresh", "request-verification", "verify-email",
                     "forgot-password", "reset-password" })
        {
            var operation = paths.GetProperty(auth + name).GetProperty("post");
            Assert.False(operation.TryGetProperty("security", out _));
        }

        foreach (var (path, method) in new[] { ("/health", "get"), (auth + "memberships", "get"),
                     (auth + "logout", "post"), (auth + "change-password", "post") })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.True(operation.GetProperty("responses").TryGetProperty("403", out _));
        }

        foreach (var prefix in new[] { "/api/v1/roles", "/api/v1/staff-roles" })
        {
            var operations = paths.EnumerateObject().Where(path => path.Name.StartsWith(prefix, StringComparison.Ordinal))
                .SelectMany(path => path.Value.EnumerateObject()).ToArray();
            Assert.Equal(6, operations.Length);
            Assert.All(operations, operation =>
                Assert.True(operation.Value.GetProperty("security")[0].TryGetProperty("Bearer", out _)));
        }

        foreach (var (prefix, count) in new[] { ("/ready", 1), ("/api/v1/organizations", 6),
                     ("/api/v1/users", 4), ("/api/v1/staff-users", 4), ("/api/v1/organization/settings", 2),
                     ("/api/v1/audit-logs", 1), ("/api/v1/staff-audit-logs", 1) })
        {
            var operations = paths.EnumerateObject().Where(path => path.Name.StartsWith(prefix, StringComparison.Ordinal))
                .SelectMany(path => path.Value.EnumerateObject()).ToArray();
            Assert.Equal(count, operations.Length);
            Assert.All(operations, operation =>
                Assert.True(operation.Value.GetProperty("security")[0].TryGetProperty("Bearer", out _)));
        }

        var login = paths.GetProperty(auth + "login").GetProperty("post");
        var example = login.GetProperty("requestBody").GetProperty("content").GetProperty("application/json")
            .GetProperty("example");
        Assert.False(example.TryGetProperty("membershipId", out _));
        var schemas = document.GetProperty("components").GetProperty("schemas");
        Assert.True(schemas.GetProperty("Credentials").GetProperty("properties").TryGetProperty("accessToken", out _));
    }

    [Fact]
    public async Task StagingDoesNotServeSwaggerOrItsDocument()
    {
        using var connection = LocalDatabaseTests.CreateConnection();
        await using var staging = _factory.WithWebHostBuilder(builder =>
            builder.UseEnvironment("Staging").UseSetting("ConnectionStrings:Platform", connection.ConnectionString));
        using var client = staging.CreateClient(new() { AllowAutoRedirect = false });
        foreach (var path in new[] { "/swagger", "/swagger/index.html", "/swagger/v1/swagger.json" })
        {
            using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound);
        }
    }
}
