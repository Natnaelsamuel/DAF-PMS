using DafPms.Host;
using DafPms.Modules.Platform;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrganizationScopes();
builder.Services.AddPlatform(builder.Configuration, builder.Environment);
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => false).Build())
    .AddPolicy(HealthAccess.Permission, HealthAccess.Policy);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions.TryAdd("code", context.ProblemDetails.Status switch
        {
            401 => "authentication_required",
            403 => "permission_denied",
            404 => "not_found",
            429 => "rate_limited",
            _ => "request_failed"
        });
    };
});

var app = builder.Build();
if (args is ["bootstrap-admin"])
{
    var created = await app.Services.BootstrapAdministratorAsync(app.Configuration, CancellationToken.None);
    Console.WriteLine(created ? "Administrator created. Verify the code before sign-in."
        : "Administrator setup refused. Check configuration, password policy and existing accounts.");
    Environment.ExitCode = created ? 0 : 1;
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseOrganizationScope();
app.UseAuthorization();
app.MapPlatform();

app.MapGet("/health", () => TypedResults.Ok(new { status = "healthy" }))
    .RequireAuthorization(HealthAccess.Permission);

app.Run();

public partial class Program;
