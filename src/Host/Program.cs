using System.Diagnostics;
using DafPms.Host;
using DafPms.Modules.Platform;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOrganizationScopes();
builder.Services.AddPlatform(builder.Configuration, builder.Environment);
builder.Services.AddStrictCors(builder.Configuration);
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddLocalSwagger();
}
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
            400 => "invalid_request",
            401 => "authentication_required",
            403 => "permission_denied",
            404 => "not_found",
            409 => "conflict",
            429 => "rate_limited",
            503 => "service_unavailable",
            _ => "request_failed"
        });
        context.ProblemDetails.Extensions.TryAdd("traceId",
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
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
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseSecurityHeaders(app.Environment);
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.DocumentTitle = "DAF-PMS API";
        options.SwaggerEndpoint("./v1/swagger.json", "DAF-PMS v1");
        options.ConfigObject.ValidatorUrl = null;
    });
}
app.UseRouting();
app.UseStructuredRequestLogging();
app.UseExceptionHandler();
app.UseCors(CorsConfiguration.PolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseOrganizationScope();
app.UseAuthorization();
app.MapPlatform();

app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("healthy")))
    .WithTags("Health").WithSummary($"Check host health with {HealthAccess.Permission}")
    .RequireAuthorization(HealthAccess.Permission);

app.MapGet("/ready", async (IServiceProvider services, CancellationToken ct) =>
    await services.CheckReadinessAsync(ct)
        ? Results.Ok(new HealthResponse("ready"))
        : Results.Problem(statusCode: 503, extensions: new Dictionary<string, object?> { ["code"] = "service_unavailable" }))
    .WithTags("Health").WithSummary($"Check database readiness with {HealthAccess.Permission}")
    .RequireAuthorization(HealthAccess.Permission)
    .Produces<HealthResponse>(200)
    .ProducesProblem(503);

app.Run();

public partial class Program;

internal sealed record HealthResponse(string Status);
