namespace DafPms.Modules.Platform.Features;

internal sealed record AuditLogView(
    Guid Id,
    Guid? ActorUserId,
    string Action,
    string EntityType,
    string EntityId,
    string ChangesJson,
    DateTimeOffset OccurredAt)
{
    public string? Actor { get; init; }
    public string? Target { get; init; }
    public string? Member { get; init; }
}

internal interface IAuditQueryStore
{
    Task<AuditLogView[]> ListCompanyAsync(int page, CancellationToken ct);
    Task<AuditLogView[]> ListStaffAsync(int page, CancellationToken ct);
}

internal sealed class AuditManagement(IAuditQueryStore store)
{
    public Task<AuditLogView[]> ListCompanyAsync(int page, CancellationToken ct) =>
        store.ListCompanyAsync(page, ct);

    public Task<AuditLogView[]> ListStaffAsync(int page, CancellationToken ct) =>
        store.ListStaffAsync(page, ct);
}
