using DafPms.Modules.Platform.Domain;
using DafPms.Shared;
using DafPms.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DafPms.Modules.Platform.Data;

internal sealed class CompanyRolesDatabase : OrganizationDbContext
{
    public CompanyRolesDatabase(DbContextOptions<CompanyRolesDatabase> options, ICurrentContext current)
        : base(options, current) => SavingChanges += AuditStore.EnforceAppendOnly;

    protected override void ConfigureModule(ModelBuilder model)
    {
        model.HasDefaultSchema("platform");
        var roles = model.Entity<CompanyRole>();
        roles.ToTable("CompanyRoles");
        roles.HasKey(x => new { x.OrganizationId, x.Id });
        roles.Property(x => x.Name).HasMaxLength(100);
        roles.Property(x => x.NormalizedName).HasMaxLength(100);
        roles.HasIndex(x => new { x.OrganizationId, x.NormalizedName }).IsUnique();
        roles.Property(x => x.Version).IsRowVersion();

        var assignments = model.Entity<CompanyAssignment>();
        assignments.ToTable("CompanyRoleAssignments");
        assignments.HasKey(x => new { x.OrganizationId, x.RoleId, x.MemberId });
        assignments.HasIndex(x => new { x.OrganizationId, x.MemberId });
        assignments.HasOne<CompanyRole>().WithMany()
            .HasForeignKey(x => new { x.OrganizationId, x.RoleId }).OnDelete(DeleteBehavior.Restrict);

        var settings = model.Entity<OrganizationSettings>();
        settings.ToTable("OrganizationSettings");
        settings.HasKey(x => x.OrganizationId);
        settings.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        settings.Property(x => x.DefaultCurrency).HasMaxLength(3).IsUnicode(false).IsRequired();
        settings.Property(x => x.DefaultLanguage).HasMaxLength(8).IsUnicode(false).IsRequired();
        settings.Property(x => x.TimeZone).HasMaxLength(64).IsRequired();
        settings.Property(x => x.Version).IsRowVersion();

        var audit = model.Entity<CompanyAuditLog>();
        audit.ToTable("CompanyAuditLogs");
        audit.HasKey(x => new { x.OrganizationId, x.Id });
        audit.Property(x => x.Action).HasMaxLength(100).IsRequired();
        audit.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        audit.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
        audit.Property(x => x.ChangesJson).IsRequired();
        audit.HasIndex(x => new { x.OrganizationId, x.OccurredAt, x.Id });

        var sequences = model.Entity<NumberSequence>();
        sequences.ToTable("NumberSequences");
        sequences.HasKey(x => new { x.OrganizationId, x.Scope });
        sequences.Property(x => x.Scope).HasMaxLength(64).IsUnicode(false).IsRequired();

        var outbox = model.Entity<OutboxMessage>();
        outbox.ToTable("OutboxMessages");
        outbox.HasKey(x => new { x.OrganizationId, x.Id });
        outbox.Property(x => x.EventType).HasMaxLength(128).IsRequired();
        outbox.Property(x => x.PayloadJson).IsRequired();
        outbox.Property(x => x.LastError).HasMaxLength(500);
        outbox.HasIndex(x => new { x.OrganizationId, x.ProcessedAt, x.OccurredAt });
        outbox.Property(x => x.Version).IsRowVersion();
    }
}

// EF tools need a model without a signed-in request. Only an explicit --connection can apply it.
internal sealed class CompanyRolesDesignFactory : IDesignTimeDbContextFactory<CompanyRolesDatabase>
{
    public CompanyRolesDatabase CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CompanyRolesDatabase>()
            .UseSqlServer(sql => sql.MigrationsHistoryTable("__CompanyRoleMigrations", "platform"))
            .Options, new RoleScope(Guid.NewGuid()));
}

// Only used before request middleware, after validating the session's grant in IdentityDatabase.
internal sealed class RoleScope(Guid organizationId) : ICurrentContext
{
    public Guid OrganizationId => organizationId;
    public Guid? UserId => null;
    public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
}
