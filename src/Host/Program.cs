using DafPms.Host;
using DafPms.Modules.Platform;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrganizationScopes();
builder.Services.AddPlatform(builder.Configuration, builder.Environment);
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
app.UseRateLimiter();
app.UseAuthentication();
app.UseOrganizationScope();
app.UseAuthorization();
app.MapPlatform();

app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("healthy")))
    .WithTags("Health").WithSummary($"Check host health with {HealthAccess.Permission}")
    .RequireAuthorization(HealthAccess.Permission);

app.Run();

public partial class Program;

internal sealed record HealthResponse(string Status);
