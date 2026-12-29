using Microsoft.AspNetCore.Authorization;

namespace DafPms.Host;

public static class HealthAccess
{
    public const string Permission = "platform.health.read";

    public static AuthorizationPolicy Policy { get; } = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim("permission", Permission)
        .Build();
}
