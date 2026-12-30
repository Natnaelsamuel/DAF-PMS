using System.Security.Claims;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class SignInRoutes
{
    internal sealed class Login
    {
        public string? Email { get; init; }
        public string? Password { get; init; }
        public Guid? MembershipId { get; init; }
    }

    internal sealed class Confirmation
    {
        public string? Email { get; init; }
        public string? Code { get; init; }
        public string? NewPassword { get; init; }
    }

    internal sealed class Refresh
    {
        public string? RefreshToken { get; init; }
    }

    internal sealed class Change
    {
        public string? CurrentPassword { get; init; }
        public string? NewPassword { get; init; }
    }

    internal static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth").RequireRateLimiting("sign-in");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapPost("/login", async (Login body, SignIn feature, CancellationToken ct) =>
            Tokens(await feature.LoginAsync(body.Email, body.Password, body.MembershipId, ct))).AllowAnonymous();

        group.MapPost("/refresh", async (Refresh body, SignIn feature, CancellationToken ct) =>
            Tokens(await feature.RefreshAsync(body.RefreshToken, ct))).AllowAnonymous();

        group.MapPost("/request-verification", async (Confirmation body, SignIn feature, CancellationToken ct) =>
        {
            await feature.RequestAsync(body.Email, true, ct);
            return Results.Accepted();
        }).AllowAnonymous();

        group.MapPost("/forgot-password", async (Confirmation body, SignIn feature, CancellationToken ct) =>
        {
            await feature.RequestAsync(body.Email, false, ct);
            return Results.Accepted();
        }).AllowAnonymous();

        group.MapPost("/verify-email", async (Confirmation body, SignIn feature, CancellationToken ct) =>
            Confirmed(await feature.VerifyAsync(body.Email, body.Code, ct))).AllowAnonymous();

        group.MapPost("/reset-password", async (Confirmation body, SignIn feature, CancellationToken ct) =>
            Confirmed(await feature.RecoverAsync(body.Email, body.Code, body.NewPassword, ct))).AllowAnonymous();

        group.MapPost("/change-password", async (Change body, ClaimsPrincipal principal, SignIn feature,
            CancellationToken ct) => Confirmed(await feature.ChangeAsync(UserId(principal), SessionId(principal),
                body.CurrentPassword, body.NewPassword, ct))).RequireAuthorization(SessionAuthentication.Change);

        group.MapPost("/logout", async (ClaimsPrincipal principal, ISessions sessions, CancellationToken ct) =>
        {
            await sessions.LogoutAsync(UserId(principal), SessionId(principal), ct);
            return Results.NoContent();
        }).RequireAuthorization(SessionAuthentication.Logout);

        group.MapGet("/memberships", async (ClaimsPrincipal principal, ISessions sessions, CancellationToken ct,
            int page = 1) => page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await sessions.MembershipsAsync(UserId(principal), page, ct)))
            .RequireAuthorization(SessionAuthentication.Memberships);
    }

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static Guid SessionId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sid")!);

    private static IResult Tokens(Credentials? result) =>
        result is null ? Error(401, "invalid_credentials") : Results.Ok(result);

    private static IResult Confirmed(bool result) =>
        result ? Results.NoContent() : Error(400, "invalid_confirmation");

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
