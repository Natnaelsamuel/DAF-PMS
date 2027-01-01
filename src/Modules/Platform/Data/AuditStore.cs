using DafPms.Modules.Platform.Contracts;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed partial class AuditStore(IdentityDatabase identity, CompanyDatabases companies,
    ICurrentContext current, TimeProvider clock) : IAuditWriter, IAuditQueryStore
{
    internal static void EnforceAppendOnly(object? sender, SavingChangesEventArgs args)
    {
        var db = (DbContext)sender!;
        if (db.ChangeTracker.Entries<AuditRecord>().Any(e =>
            e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit records are append-only.");
        }
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken ct)
    {
        if (entry.ActorUserId is not null && entry.ActorUserId != current.UserId)
        {
            throw new InvalidOperationException("The audit actor must match the active account.");
        }
        var now = clock.GetUtcNow();
        if (entry.OrganizationId is { } orgId)
        {
            if (orgId != current.OrganizationId)
            {
                throw new InvalidOperationException("The audit organization must match the active scope.");
            }
            await using var company = companies.Open(current);
            company.Set<CompanyAuditLog>().Add(CompanyAuditLog.Record(
                current.UserId, entry.Action, entry.EntityType, entry.EntityId, entry.Changes, now));
            await company.SaveChangesAsync(ct);
            return;
        }

        if (current.UserId is null || !current.Permissions.Overlaps(Permissions.Staff))
        {
            throw new InvalidOperationException("Staff audit entries require a platform staff scope.");
        }
        identity.StaffAuditLogs.Add(StaffAuditLog.Record(
            current.UserId, entry.Action, entry.EntityType, entry.EntityId, entry.Changes, now));
        await identity.SaveChangesAsync(ct);
    }

    public async Task<AuditLogView[]> ListCompanyAsync(int page, CancellationToken ct)
    {
        await using var company = companies.Open(current);
        var rows = await company.Set<CompanyAuditLog>().AsNoTracking()
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(x => new AuditLogView(x.Id, x.ActorUserId, x.Action, x.EntityType, x.EntityId, x.ChangesJson, x.OccurredAt))
            .ToArrayAsync(ct);
        return await DescribeAsync(rows, company, ct);
    }

    public async Task<AuditLogView[]> ListStaffAsync(int page, CancellationToken ct)
    {
        var rows = await identity.StaffAuditLogs.AsNoTracking()
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(x => new AuditLogView(x.Id, x.ActorUserId, x.Action, x.EntityType, x.EntityId, x.ChangesJson, x.OccurredAt))
            .ToArrayAsync(ct);
        return await DescribeAsync(rows, null, ct);
    }
}
