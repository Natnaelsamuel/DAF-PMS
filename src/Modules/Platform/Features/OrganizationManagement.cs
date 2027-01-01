using DafPms.Modules.Platform.Domain;

namespace DafPms.Modules.Platform.Features;

internal enum PlatformError { None, Invalid, Forbidden, Missing, Conflict, Capacity }

internal sealed record OrganizationView(
    Guid Id,
    string Name,
    string Tin,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    byte[] Version)
{
    public ApplicationView? Application { get; init; }
    public SubscriptionView? Subscription { get; init; }

    public static OrganizationView From(Organization org) => new(
        org.Id, org.Name, org.Tin, org.Status.ToString(), org.CreatedAt, org.UpdatedAt, org.Version);
}

internal sealed record OrganizationCreate(string Name, string Tin);
internal sealed record OrganizationUpdate(string Name, string Tin, byte[] Version);
internal sealed record OrganizationStatusChange(byte[] Version);
internal sealed record OrganizationResult(PlatformError Error = PlatformError.None, OrganizationView? Organization = null);

internal interface IOrganizationStore
{
    Task<OrganizationView[]> ListAsync(int page, CancellationToken ct);
    Task<OrganizationView?> GetAsync(Guid id, CancellationToken ct);
    Task<OrganizationResult> CreateAsync(string name, string tin, CancellationToken ct);
    Task<OrganizationResult> UpdateAsync(Guid id, string name, string tin, byte[] version, CancellationToken ct);
    Task<OrganizationResult> SetStatusAsync(Guid id, bool deactivate, byte[] version, CancellationToken ct);
}

internal sealed class OrganizationManagement(IOrganizationStore store)
{
    public Task<OrganizationView[]> ListAsync(int page, CancellationToken ct) => store.ListAsync(page, ct);

    public Task<OrganizationView?> GetAsync(Guid id, CancellationToken ct) => store.GetAsync(id, ct);

    public Task<OrganizationResult> CreateAsync(string? name, string? tin, CancellationToken ct)
    {
        if (!ValidName(name) || !ValidTin(tin))
        {
            return Task.FromResult(new OrganizationResult(PlatformError.Invalid));
        }

        return store.CreateAsync(name!.Trim(), tin!.Trim(), ct);
    }

    public Task<OrganizationResult> UpdateAsync(Guid id, string? name, string? tin, byte[]? version, CancellationToken ct)
    {
        if (!ValidName(name) || !ValidTin(tin) || version is not { Length: 8 })
        {
            return Task.FromResult(new OrganizationResult(PlatformError.Invalid));
        }

        return store.UpdateAsync(id, name!.Trim(), tin!.Trim(), version, ct);
    }

    public Task<OrganizationResult> SetStatusAsync(Guid id, bool deactivate, byte[]? version, CancellationToken ct)
    {
        if (version is not { Length: 8 })
        {
            return Task.FromResult(new OrganizationResult(PlatformError.Invalid));
        }

        return store.SetStatusAsync(id, deactivate, version, ct);
    }

    private static bool ValidName(string? name) => name?.Trim() is { Length: > 0 and <= 200 } && !name.Any(char.IsControl);
    private static bool ValidTin(string? tin) => tin?.Trim() is { Length: > 0 and <= 64 } && !tin.Any(char.IsControl);
}
