using System.Collections.Frozen;
using System.Security.Claims;
using DafPms.Shared;

namespace DafPms.Host;

internal sealed class OrganizationContext : ICurrentContext
{
    private Guid? _organizationId;
    private bool _initialized;

    public Guid? UserId { get; private set; }

    public Guid OrganizationId => _organizationId
        ?? throw new InvalidOperationException("An organization context is required.");

    public IReadOnlySet<string> Permissions { get; private set; } = FrozenSet<string>.Empty;

    public void InitializeRequest(ClaimsPrincipal principal)
    {
        BeginScope();
        var identities = principal.Identities.Where(identity => identity.IsAuthenticated).ToArray();
        if (identities is not [var identity])
        {
            return;
        }

        UserId = ReadId(identity, ClaimTypes.NameIdentifier, "sub");
        if (UserId is null)
        {
            return;
        }

        _organizationId = ReadId(identity, "organization_id");
        Permissions = identity.FindAll("permission").Select(claim => claim.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToFrozenSet(StringComparer.Ordinal);
    }

    public void InitializeJob(Guid organizationId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(organizationId, Guid.Empty);
        BeginScope();
        _organizationId = organizationId;
    }

    private void BeginScope()
    {
        if (_initialized)
        {
            throw new InvalidOperationException("An organization scope cannot be reassigned.");
        }

        _initialized = true;
    }

    private static Guid? ReadId(ClaimsIdentity identity, params string[] types)
    {
        var values = identity.Claims.Where(claim => types.Contains(claim.Type))
            .Select(claim => claim.Value).Distinct().ToArray();
        return values is [var value] && Guid.TryParse(value, out var id) && id != Guid.Empty
            ? id : null;
    }
}
