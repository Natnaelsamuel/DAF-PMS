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
    public const string Change = "platform.password.change";
    public const string Logout = "platform.session.end";
    public const string Memberships = "platform.membership.list";
    public const string Health = "platform.health.read";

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
        identity.AddClaim(new Claim("permission", Change));
        identity.AddClaim(new Claim("permission", Logout));
        if (!user.MustChangePassword)
        {
            if (user.PlatformAdministrator)
            {
                identity.AddClaim(new Claim("permission", Health));
            }
            else
            {
                identity.AddClaim(new Claim("permission", Memberships));
                if (user.OrganizationId is { } organization)
                {
                    identity.AddClaim(new Claim("organization_id", organization.ToString()));
                }
            }
        }

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), NameOfScheme));
    }
}
