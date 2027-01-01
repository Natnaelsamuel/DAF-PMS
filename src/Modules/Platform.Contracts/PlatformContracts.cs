namespace DafPms.Modules.Platform.Contracts;

public sealed record AuditEntry(
    Guid? OrganizationId,
    Guid? ActorUserId,
    string Action,
    string EntityType,
    string EntityId,
    IReadOnlyDictionary<string, object?>? Changes = null);

public interface IAuditWriter
{
    Task WriteAsync(AuditEntry entry, CancellationToken ct);
}

public interface INumberingService
{
    Task<long> NextAsync(string scope, CancellationToken ct);
    Task<string> NextFormattedAsync(string scope, string prefix, int digits = 6, CancellationToken ct = default);
}

public interface IOutboxWriter
{
    Task EnqueueAsync(string eventType, object payload, CancellationToken ct);
    Task EnqueueAsync(Guid organizationId, string eventType, object payload, CancellationToken ct);
}
