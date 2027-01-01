using System.Data;
using DafPms.Modules.Platform.Contracts;
using DafPms.Modules.Platform.Domain;
using DafPms.Shared;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class NumberingService(IdentityDatabase identity, CompanyDatabases companies, ICurrentContext current)
    : INumberingService
{
    public async Task<long> NextAsync(string scope, CancellationToken ct)
    {
        var orgId = current.OrganizationId;
        var normalized = NumberSequence.NormalizeScope(scope);

        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct) : null;
        await using var company = companies.Open(current);

        // Atomic SQL Server upsert with HOLDLOCK prevents duplicate numbers under concurrency.
        var results = await company.Database.SqlQuery<long>($"""
            MERGE [platform].[NumberSequences] WITH (HOLDLOCK) AS target
            USING (SELECT {orgId} AS OrganizationId, {normalized} AS Scope) AS source
            ON target.OrganizationId = source.OrganizationId AND target.Scope = source.Scope
            WHEN MATCHED THEN
                UPDATE SET CurrentValue = target.CurrentValue + 1
            WHEN NOT MATCHED THEN
                INSERT (OrganizationId, Scope, CurrentValue) VALUES (source.OrganizationId, source.Scope, 1)
            OUTPUT inserted.CurrentValue AS [Value];
            """).ToListAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        return results.Single();
    }

    public async Task<string> NextFormattedAsync(string scope, string prefix, int digits = 6, CancellationToken ct = default)
    {
        NumberSequence.ValidateFormat(prefix, digits);
        var next = await NextAsync(scope, ct);
        return NumberSequence.Format(prefix, next, digits);
    }
}
