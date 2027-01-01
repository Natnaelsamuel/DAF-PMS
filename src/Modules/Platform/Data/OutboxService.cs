using System.Text.Json;
using DafPms.Modules.Platform.Contracts;
using DafPms.Modules.Platform.Domain;
using DafPms.Shared;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class OutboxService(CompanyDatabases companies, ICurrentContext current, TimeProvider clock)
    : IOutboxWriter
{
    public Task EnqueueAsync(string eventType, object payload, CancellationToken ct) =>
        EnqueueAsync(current.OrganizationId, eventType, payload, ct);

    public async Task EnqueueAsync(Guid organizationId, string eventType, object payload, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(organizationId, Guid.Empty);
        if (organizationId != current.OrganizationId)
        {
            throw new InvalidOperationException("The outbox organization must match the active scope.");
        }
        var json = JsonSerializer.Serialize(payload);
        await using var company = companies.Open(current);
        company.Set<OutboxMessage>().Add(OutboxMessage.Create(eventType, json, clock.GetUtcNow()));
        await company.SaveChangesAsync(ct);
    }

    public async Task<int> DispatchPendingAsync(Func<OutboxMessage, CancellationToken, Task> handler,
        int batchSize, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        await using var company = companies.Open(current);
        var pending = await company.Set<OutboxMessage>()
            .Where(m => m.ProcessedAt == null)
            .OrderBy(m => m.Attempts).ThenBy(m => m.OccurredAt).ThenBy(m => m.Id)
            .Select(m => m.Id).Take(batchSize)
            .ToArrayAsync(ct);

        var processed = 0;
        foreach (var id in pending)
        {
            ct.ThrowIfCancellationRequested();
            // Recheck under a per-message update lock before calling the handler.
            // Delivery is at least once. Consumers must deduplicate by message ID.
            await using var transaction = company.Database.CurrentTransaction is null
                ? await company.Database.BeginTransactionAsync(ct) : null;
            var message = await company.Set<OutboxMessage>().FromSql($"""
                SELECT * FROM [platform].[OutboxMessages] WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                WHERE [OrganizationId] = {current.OrganizationId} AND [Id] = {id} AND [ProcessedAt] IS NULL
                """).SingleOrDefaultAsync(ct);
            if (message is null)
            {
                continue;
            }
            try
            {
                await handler(message, ct);
                message.MarkProcessed(clock.GetUtcNow());
                processed++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.RecordFailure();
            }
            await company.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            company.ChangeTracker.Clear();
        }

        return processed;
    }
}
