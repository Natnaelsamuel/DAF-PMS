using System.Data.Common;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DafPms.Integration;

public sealed class RegistrationConcurrencyTests
{
    [Fact]
    public async Task IndependentReviewersCreateOneOrganizationAndAdministrator()
    {
        var ct = TestContext.Current.CancellationToken;
        using var local = LocalDatabaseTests.CreateConnection();
        var connection = new SqlConnectionStringBuilder(local.ConnectionString) { Pooling = false }.ConnectionString;
        await using var owner = new SqlConnection(connection);
        await owner.OpenAsync(ct);
        var tables = new ReviewTables();
        var options = new DbContextOptionsBuilder<IdentityDatabase>().UseSqlServer(connection)
            .AddInterceptors(tables).Options;
        await using var setup = new IdentityDatabase(options);
        await using var roles = new CompanyDatabases(setup, [tables]).Open(new RoleScope(Guid.NewGuid()));
        await tables.CreateAsync(owner, setup, ct);
        await tables.CreateAsync(owner, roles, ct);

        var user = Account.Register(Guid.NewGuid().ToString("N") + "@example.invalid");
        user.NormalizedEmail = user.Email!.ToUpperInvariant();
        user.EmailConfirmed = true;
        var entry = Registration.Submit(user.Id, "Fixture", Guid.NewGuid().ToString("N"),
            null, null, null, null, null, DateTimeOffset.UtcNow);
        var plan = SubscriptionPlan.Publish("Fixture", 1m, 30, 1);
        setup.AddRange(user, entry, plan);
        await setup.SaveChangesAsync(ct);
        var decision = new Decision(entry.Version, plan.Id);
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workers = Enumerable.Range(0, 3).Select(_ => ReviewAsync()).ToArray();
        var results = await Task.WhenAll(workers);
        Assert.Single(results, result => result == OnboardingError.None);
        Assert.Equal(2, results.Count(result => result == OnboardingError.Conflict));
        setup.ChangeTracker.Clear();
        var org = await setup.Organizations.SingleAsync(ct);
        var member = await setup.Grants.SingleAsync(ct);
        Assert.Equal(org.Id, (await setup.Registrations.SingleAsync(ct)).ApprovedOrganizationId);
        Assert.Equal(user.Id, member.AccountId);
        await using var company = new CompanyDatabases(setup, [tables]).Open(new RoleScope(org.Id));
        Assert.Equal(member.Id, (await company.Set<CompanyAssignment>().SingleAsync(ct)).MemberId);
        Assert.Single(await company.Set<CompanyRole>().ToListAsync(ct));

        async Task<OnboardingError> ReviewAsync()
        {
            await using var db = new IdentityDatabase(options);
            var store = new OnboardingStore(db, new CompanyDatabases(db, [tables]), new Reviewer(), TimeProvider.System);
            await db.Database.OpenConnectionAsync(ct);
            if (Interlocked.Increment(ref ready) == 3) start.SetResult();
            await start.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            return await store.DecideAsync(entry.Id, decision, ct);
        }
    }

    [Fact]
    public async Task CompetingAdmissionsCannotBothTakeTheLastSeat()
    {
        var ct = TestContext.Current.CancellationToken;
        using var local = LocalDatabaseTests.CreateConnection();
        var connection = new SqlConnectionStringBuilder(local.ConnectionString) { Pooling = false }.ConnectionString;
        await using var owner = new SqlConnection(connection);
        await owner.OpenAsync(ct);
        var tables = new ReviewTables();
        var options = new DbContextOptionsBuilder<IdentityDatabase>().UseSqlServer(connection)
            .AddInterceptors(tables).Options;
        await using var setup = new IdentityDatabase(options);
        await tables.CreateAsync(owner, setup, ct);
        var now = DateTimeOffset.UtcNow;
        var plan = SubscriptionPlan.Publish("Fixture", 1m, 30, 2);
        var org = Organization.Create("Fixture", Guid.NewGuid().ToString("N"), now);
        org.AssignPlan(plan, Organization.Today(now).AddDays(30), now);
        setup.AddRange(plan, org, new LoginGrant(Guid.NewGuid(), org.Id));
        await setup.SaveChangesAsync(ct);

        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var results = await Task.WhenAll(AdmitAsync(), AdmitAsync());
        Assert.Single(results, admitted => admitted);
        Assert.Equal(2, await setup.Grants.CountAsync(ct));

        async Task<bool> AdmitAsync()
        {
            await using var db = new IdentityDatabase(options);
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            if (Interlocked.Increment(ref ready) == 2) start.SetResult();
            await start.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            if (!await SubscriptionAccess.CanAddAsync(db, org.Id, now, ct)) return false;
            db.Grants.Add(new LoginGrant(Guid.NewGuid(), org.Id));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
    }

    private sealed class Reviewer : ICurrentContext
    {
        public Guid OrganizationId => throw new InvalidOperationException();
        public Guid? UserId { get; } = Guid.NewGuid();
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }

    // Share only temporary tables across real transactions. The owner connection controls their lifetime.
    // Other integration tests exercise the full constraints in the migrated rollback schema.
    private sealed class ReviewTables : DbCommandInterceptor
    {
        private readonly string _prefix = $"##Review_{Guid.NewGuid():N}_";

        public async Task CreateAsync(SqlConnection owner, DbContext db, CancellationToken ct)
        {
            foreach (var table in db.Model.GetRelationalModel().Tables)
            {
                var columns = table.Columns.Select(c => $"[{c.Name}] {c.StoreType} {(c.IsNullable ? "NULL" : "NOT NULL")}");
                var keys = table.PrimaryKey!.Columns.Select(c => $"[{c.Name}]");
                var sql = $"CREATE TABLE [{_prefix}{table.Name}] ({string.Join(",", columns)}, PRIMARY KEY ({string.Join(",", keys)}))";
                await using var command = new SqlCommand(sql, owner);
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = command.CommandText.Replace("[platform].[", $"[{_prefix}");
            return ValueTask.FromResult(result);
        }
    }
}
