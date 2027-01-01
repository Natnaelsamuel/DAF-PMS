using System.Data.Common;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DafPms.Integration;

// Independent transactions cannot share the rollback fixture. SQL Server removes these
// temporary tables when the non-pooled owner connection closes. Only synthetic events are used.
public sealed class PlatformConcurrencyTests
{
    [Fact]
    public async Task IndependentWorkersAllocateDistinctNumbersAndDispatchEachMessageOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        using var local = LocalDatabaseTests.CreateConnection();
        var connectionString = new SqlConnectionStringBuilder(local.ConnectionString) { Pooling = false }.ConnectionString;
        await using var owner = new SqlConnection(connectionString);
        await owner.OpenAsync(ct);
        var tables = new TemporaryTables();
        await using var setup = new SqlCommand(tables.Redirect("""
            CREATE TABLE [platform].[NumberSequences] (
                OrganizationId uniqueidentifier NOT NULL, Scope varchar(64) NOT NULL, CurrentValue bigint NOT NULL,
                PRIMARY KEY (OrganizationId, Scope));
            CREATE TABLE [platform].[OutboxMessages] (
                OrganizationId uniqueidentifier NOT NULL, Id uniqueidentifier NOT NULL, EventType nvarchar(128) NOT NULL,
                PayloadJson nvarchar(max) NOT NULL, OccurredAt datetimeoffset NOT NULL, ProcessedAt datetimeoffset NULL,
                Attempts int NOT NULL, LastError nvarchar(500) NULL, Version rowversion NOT NULL,
                PRIMARY KEY (OrganizationId, Id));
            """), owner);
        await setup.ExecuteNonQueryAsync(ct);

        var scope = new RoleScope(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<IdentityDatabase>().UseSqlServer(connectionString).Options;
        await using var sender = new IdentityDatabase(options);
        await Queue(sender).EnqueueAsync("record.created", new { }, ct);
        var calls = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workers = Enumerable.Range(0, 6).Select(_ => WorkAsync()).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(workers);
        Assert.Equal([1L, 2L, 3L, 4L, 5L, 6L], results.Select(r => r.Number).Order());
        Assert.Equal(1, calls);
        Assert.Equal(1, results.Sum(r => r.Delivered));

        OutboxService Queue(IdentityDatabase db) => new(new CompanyDatabases(db, [tables]), scope, TimeProvider.System);

        async Task<(long Number, int Delivered)> WorkAsync()
        {
            await using var db = new IdentityDatabase(options);
            var numbers = new NumberingService(db, new CompanyDatabases(db, [tables]), scope);
            await start.Task.WaitAsync(ct);
            var number = await numbers.NextAsync("record", ct);
            return (number, await Queue(db).DispatchPendingAsync(HandleAsync, 1, ct));
        }

        async Task HandleAsync(OutboxMessage message, CancellationToken cancellation)
        {
            Interlocked.Increment(ref calls);
            await Task.Delay(150, cancellation);
        }
    }

    private sealed class TemporaryTables : DbCommandInterceptor
    {
        private readonly string _prefix = $"##Platform_{Guid.NewGuid():N}_";
        public string Redirect(string sql) => sql.Replace("[platform].[NumberSequences]", $"[{_prefix}Numbers]")
            .Replace("[platform].[OutboxMessages]", $"[{_prefix}Messages]");

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = Redirect(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
