using DafPms.Modules.Platform.Domain;
using DafPms.Shared;
using DafPms.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DafPms.Modules.Platform.Data;

internal sealed class CompanyRolesDatabase(DbContextOptions<CompanyRolesDatabase> options, ICurrentContext current)
    : OrganizationDbContext(options, current)
{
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
