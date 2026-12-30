using System.Data.Common;
using System.Text.RegularExpressions;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

// Run the real migration in an isolated schema and roll back the entire fixture.
// This also lets the one-time setup run when a developer already has a local administrator.
internal sealed class SignInDatabase : WebApplicationFactory<Program>, ICodeDelivery
{
    private readonly SqlConnection _connection = LocalDatabaseTests.CreateConnection();
    private readonly FixtureSchema _schema = new();
    private SqlTransaction _transaction = null!;
    public ManualClock Clock { get; } = new();
    public bool Available => true;
    public string? Code { get; private set; }
    public int Deliveries { get; private set; }

    public Task DeliverAsync(string email, string code, bool verification, CancellationToken ct)
    {
        Code = code;
        Deliveries++;
        return Task.CompletedTask;
    }

    public async Task PrepareAsync(CancellationToken ct)
    {
        await _connection.OpenAsync(ct);
        _transaction = (SqlTransaction)await _connection.BeginTransactionAsync(ct);
        await using var db = Open();
        await ApplyAsync(db, ct);
        await using var company = new CompanyDatabases(db, [_schema]).Open(new RoleScope(Guid.NewGuid()));
        await ApplyAsync(company, ct);
    }

    private async Task ApplyAsync(DbContext db, CancellationToken ct)
    {
        var script = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.NoTransactions);
        foreach (var batch in Regex.Split(_schema.Redirect(script), @"(?m)^GO\s*$"))
        {
            if (!string.IsNullOrWhiteSpace(batch))
            {
                await using var command = new SqlCommand(batch, _connection, _transaction);
                await command.ExecuteNonQueryAsync(ct);
            }
        }
    }

    public IdentityDatabase Open()
    {
        var options = new DbContextOptionsBuilder<IdentityDatabase>()
            .UseSqlServer(_connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "platform"))
            .AddInterceptors(_schema).Options;
        var db = new IdentityDatabase(options);
        db.Database.UseTransaction(_transaction);
        return db;
    }

    public CompanyRolesDatabase OpenCompany(IdentityDatabase db, Guid organization) =>
        new CompanyDatabases(db, [_schema]).Open(new RoleScope(organization));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
        {
            services.AddScoped(_ => Open());
            services.AddSingleton<IInterceptor>(_schema);
            services.AddSingleton<ICodeDelivery>(this);
            services.AddSingleton<TimeProvider>(Clock);
        });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
        }
        await _connection.DisposeAsync();
    }

    internal sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan time) => _now += time;
    }

    private sealed class FixtureSchema : DbCommandInterceptor
    {
        private readonly string _name = $"SignIn_{Guid.NewGuid():N}";

        public string Redirect(string sql) => sql.Replace("[platform]", $"[{_name}]")
            .Replace("N'platform'", $"N'{_name}'");

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = Redirect(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = Redirect(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
