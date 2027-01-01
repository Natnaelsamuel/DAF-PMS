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

    internal class EmailRequest
    {
        public string? Email { get; init; }
    }

    internal class Verification : EmailRequest
    {
        public string? Code { get; init; }
    }

    internal sealed class Reset : Verification
    {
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
        var group = routes.MapGroup("/api/v1/auth").WithTags("Sign-in").RequireRateLimiting("sign-in");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapPost("/login", async (Login body, SignIn feature, CancellationToken ct) =>
            Tokens(await feature.LoginAsync(body.Email, body.Password, body.MembershipId, ct)))
            .AllowAnonymous().WithSummary("Sign in with a verified email")
            .WithDescription("Omit membershipId for a platform account or to list your memberships. " +
                "Copy accessToken into Authorize. If mustChangePassword is true, change your password and sign in again.")
            .Produces<Credentials>().ProducesProblem(401);

        group.MapPost("/refresh", async (Refresh body, SignIn feature, CancellationToken ct) =>
            Tokens(await feature.RefreshAsync(body.RefreshToken, ct)))
            .AllowAnonymous().WithSummary("Replace both tokens using the latest refresh token")
            .WithDescription("Reusing an old refresh token revokes the session. Update Authorize with the new access token.")
            .Produces<Credentials>().ProducesProblem(401);

        group.MapPost("/request-verification", async (EmailRequest body, SignIn feature, CancellationToken ct) =>
        {
            await feature.RequestAsync(body.Email, true, ct);
            return Results.Accepted();
        }).AllowAnonymous().WithSummary("Request a new verification code").Produces(202);

        group.MapPost("/forgot-password", async (EmailRequest body, SignIn feature, CancellationToken ct) =>
        {
            await feature.RequestAsync(body.Email, false, ct);
            return Results.Accepted();
        }).AllowAnonymous().WithSummary("Request a password reset code").Produces(202);

        group.MapPost("/verify-email", async (Verification body, SignIn feature, CancellationToken ct) =>
            Confirmed(await feature.VerifyAsync(body.Email, body.Code, ct)))
            .AllowAnonymous().WithSummary("Confirm your email before signing in").Produces(204).ProducesProblem(400);

        group.MapPost("/reset-password", async (Reset body, SignIn feature, CancellationToken ct) =>
            Confirmed(await feature.RecoverAsync(body.Email, body.Code, body.NewPassword, ct)))
            .AllowAnonymous().WithSummary("Reset your password with a recovery code").Produces(204).ProducesProblem(400);

        group.MapPost("/change-password", async (Change body, ClaimsPrincipal principal, SignIn feature,
            CancellationToken ct) => Confirmed(await feature.ChangeAsync(UserId(principal), SessionId(principal),
                body.CurrentPassword, body.NewPassword, ct))).RequireAuthorization(Permissions.ChangePassword)
            .WithSummary("Replace your password and end all sessions").Produces(204).ProducesProblem(400);

        group.MapPost("/logout", async (ClaimsPrincipal principal, ISessions sessions, CancellationToken ct) =>
        {
            await sessions.LogoutAsync(UserId(principal), SessionId(principal), ct);
            return Results.NoContent();
        }).RequireAuthorization(Permissions.Logout).WithSummary("End this session").Produces(204);

        group.MapGet("/me", async (ClaimsPrincipal principal, ISessions sessions, CancellationToken ct, int page = 1) =>
        {
            if (page is < 1 or > 1000000)
            {
                return Error(400, "invalid_page");
            }
            var profile = await sessions.DescribeAsync(UserId(principal), SessionId(principal),
                principal.FindAll("permission").Select(claim => claim.Value).Order(StringComparer.Ordinal).ToArray(),
                page, ct);
            return profile is null ? Error(401, "authentication_required") : Results.Ok(profile);
        }).RequireAuthorization(Permissions.ReadSession)
            .WithSummary("Show my current permissions and active company memberships")
            .Produces<SessionView>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);

        group.MapGet("/memberships", async (ClaimsPrincipal principal, ISessions sessions, CancellationToken ct,
            int page = 1) => page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await sessions.MembershipsAsync(UserId(principal), page, ct)))
            .RequireAuthorization(Permissions.Memberships)
            .WithSummary("List your company membership IDs").Produces<Guid[]>().ProducesProblem(400);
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
