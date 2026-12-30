using DafPms.Shared;
using DafPms.Shared.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace DafPms.Integration;

// Only the integration project contains these entities. SQL Server rolls back both DDL and rows.
internal sealed class IsolationDatabase : IAsyncDisposable
{
    private readonly SqlConnection _connection = LocalDatabaseTests.CreateConnection();
    private SqlTransaction? _transaction;

    internal Guid First { get; } = Guid.NewGuid();
    internal Guid Second { get; } = Guid.NewGuid();
    internal Guid FirstParent { get; } = Guid.NewGuid();
    internal Guid SecondParent { get; } = Guid.NewGuid();
    internal Guid FirstChild { get; } = Guid.NewGuid();
    internal Guid SecondChild { get; } = Guid.NewGuid();

    internal async Task InitializeAsync(CancellationToken cancellation)
    {
        await _connection.OpenAsync(cancellation);
        _transaction = (SqlTransaction)await _connection.BeginTransactionAsync(cancellation);

        await using var first = Open(First);
        await first.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(cancellation);
        await SeedAsync(first, FirstParent, FirstChild, cancellation);
        await using var second = Open(Second);
        await SeedAsync(second, SecondParent, SecondChild, cancellation);
    }

    private static async Task SeedAsync(ProbeContext db, Guid parent, Guid child, CancellationToken cancellation)
    {
        db.Add(new ProbeParent { Id = parent, Code = "A-01" });
        db.Add(new ProbeChild { Id = child, ParentId = parent });
        await db.SaveChangesAsync(cancellation);
    }

    internal ProbeContext Open(Guid organizationId) => Open(new TestScope(organizationId));

    internal ProbeContext Open(ICurrentContext current)
    {
        var options = new DbContextOptionsBuilder<ProbeContext>().UseSqlServer(_connection).Options;
        var db = new ProbeContext(options, current);
        db.Database.UseTransaction(_transaction ?? throw new InvalidOperationException("No test transaction."));
        return db;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_transaction is not null)
            {
                await _transaction.DisposeAsync();
            }
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }

    private sealed record TestScope(Guid OrganizationId) : ICurrentContext
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}

internal sealed class ProbeContext(DbContextOptions<ProbeContext> options, ICurrentContext current)
    : OrganizationDbContext(options, current)
{
    private static readonly string Suffix = Guid.NewGuid().ToString("N");

    protected override void ConfigureModule(ModelBuilder builder)
    {
        var parent = builder.Entity<ProbeParent>();
        parent.ToTable("IsolationParent_" + Suffix);
        parent.Property(row => row.Code).HasMaxLength(20);
        parent.Property(row => row.Version).IsRowVersion();
        parent.HasIndex(row => new { row.OrganizationId, row.Code }).IsUnique();

        var child = builder.Entity<ProbeChild>();
        child.ToTable("IsolationChild_" + Suffix);
        child.HasQueryFilter("Active", row => !row.Archived);
        child.HasOne<ProbeParent>().WithMany()
            .HasForeignKey(row => new { row.OrganizationId, row.ParentId })
            .HasPrincipalKey(row => new { row.OrganizationId, row.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProbeParent : IOrganizationOwned
{
    public Guid Id { get; init; }
    public Guid OrganizationId { get; private set; }
    public required string Code { get; set; }
    public byte[] Version { get; private set; } = [];
}

internal sealed class ProbeChild : IOrganizationOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Guid ParentId { get; set; }
    public bool Archived { get; init; }
    public string Label { get; set; } = "Original";
}
