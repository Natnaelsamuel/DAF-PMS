using System.Security.Claims;
using System.Text.Encodings.Web;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DafPms.Modules.Platform.Endpoints;

internal sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ISessions sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string NameOfScheme = "Bearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (header.Length != 71 || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var user = await sessions.AuthenticateAsync(header[7..], Context.RequestAborted);
        if (user is null)
        {
            return AuthenticateResult.NoResult();
        }

        var identity = new ClaimsIdentity(NameOfScheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.AccountId.ToString()));
        identity.AddClaim(new Claim("sid", user.SessionId.ToString()));
        identity.AddClaim(new Claim("permission", Permissions.ChangePassword));
        identity.AddClaim(new Claim("permission", Permissions.Logout));
        if (!user.MustChangePassword)
        {
            identity.AddClaim(new Claim("permission", Permissions.ReadSession));
            foreach (var code in user.Granted)
            {
                identity.AddClaim(new Claim("permission", code));
            }
            if (user.PlatformStaff)
            {
                identity.AddClaim(new Claim("platform_staff", "true"));
            }
            else
            {
                identity.AddClaim(new Claim("permission", Permissions.Memberships));
                identity.AddClaim(new Claim("permission", Permissions.SubmitRegistration));
                if (user.OrganizationId is { } organization)
                {
                    identity.AddClaim(new Claim("organization_id", organization.ToString()));
                }
            }
        }

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), NameOfScheme));
    }
}
