using DafPms.Host;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

// No sign-in or session issuance in Phase 0. Only the test server supplies a principal.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => false).Build())
    .AddPolicy(HealthAccess.Permission, HealthAccess.Policy);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["code"] = context.ProblemDetails.Status switch
        {
            401 => "authentication_required",
            403 => "permission_denied",
            404 => "not_found",
            _ => "request_failed"
        };
    };
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => TypedResults.Ok(new { status = "healthy" }))
    .RequireAuthorization(HealthAccess.Permission);

app.Run();

public partial class Program;
