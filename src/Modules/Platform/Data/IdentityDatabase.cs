using DafPms.Modules.Platform.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class IdentityDatabase : IdentityUserContext<Account, Guid>
{
    public IdentityDatabase(DbContextOptions<IdentityDatabase> options)
        : base(options) => SavingChanges += AuditStore.EnforceAppendOnly;

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<StaffAuditLog> StaffAuditLogs => Set<StaffAuditLog>();
    public DbSet<LoginGrant> Grants => Set<LoginGrant>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<RegistrationForm> RegistrationForms => Set<RegistrationForm>();
    public DbSet<SubscriptionPlan> Plans => Set<SubscriptionPlan>();

    public IQueryable<LoginGrant> ActiveGrants(DateTimeOffset now)
    {
        var cutoff = Organization.Today(now).AddDays(-Organization.GraceDays);
        return Grants.Where(grant => !grant.Disabled && Organizations.Any(org =>
            org.Id == grant.OrganizationId && org.Status == OrganizationStatus.Active && !org.Suspended &&
            (org.RenewalDate == null || org.RenewalDate > cutoff)));
    }
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<SpentRefresh> Spent => Set<SpentRefresh>();
    public DbSet<EmailChallenge> Challenges => Set<EmailChallenge>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasDefaultSchema("platform");
        OnboardingModel.Configure(model);
        var account = model.Entity<Account>();
        account.ToTable("Accounts");
        account.Property(x => x.Email).IsRequired();
        account.Property(x => x.NormalizedEmail).IsRequired();
        account.HasIndex(x => x.NormalizedEmail).IsUnique();
        account.HasIndex(x => x.IsBootstrapAdministrator).IsUnique()
            .HasFilter("[IsBootstrapAdministrator] = 1");
        account.Property(x => x.Version).IsRowVersion();

        var grant = model.Entity<LoginGrant>();
        grant.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId);
        grant.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        grant.Property(x => x.Version).IsRowVersion();
        grant.HasAlternateKey(x => new { x.AccountId, x.Id });
        grant.HasIndex(x => new { x.AccountId, x.OrganizationId }).IsUnique();
        grant.HasIndex(x => new { x.OrganizationId, x.Id }).IsUnique();

        var roles = model.Entity<StaffRole>();
        roles.ToTable("StaffRoles");
        roles.Property(x => x.Name).HasMaxLength(100);
        roles.Property(x => x.NormalizedName).HasMaxLength(100);
        roles.HasIndex(x => x.NormalizedName).IsUnique();
        roles.Property(x => x.Version).IsRowVersion();

        var assignments = model.Entity<StaffAssignment>();
        assignments.ToTable("StaffRoleAssignments");
        assignments.HasKey(x => new { x.RoleId, x.MemberId });
        assignments.HasOne<StaffRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        assignments.HasOne<Account>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);

        var session = model.Entity<Session>();
        session.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId);
        session.HasOne<LoginGrant>().WithMany().HasForeignKey(x => new { x.AccountId, x.GrantId })
            .HasPrincipalKey(x => new { x.AccountId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        session.Property(x => x.AccessHash).HasMaxLength(64).IsUnicode(false);
        session.Property(x => x.RefreshHash).HasMaxLength(64).IsUnicode(false);
        session.HasIndex(x => x.AccessHash).IsUnique();
        session.HasIndex(x => x.RefreshHash).IsUnique();
        session.Property(x => x.Version).IsRowVersion();

        var spent = model.Entity<SpentRefresh>();
        spent.HasKey(x => x.Hash);
        spent.Property(x => x.Hash).HasMaxLength(64).IsUnicode(false);
        spent.HasOne<Session>().WithMany().HasForeignKey(x => x.SessionId);

        var code = model.Entity<EmailChallenge>();
        code.HasKey(x => x.AccountId);
        code.HasOne<Account>().WithOne().HasForeignKey<EmailChallenge>(x => x.AccountId);
        code.Property(x => x.Digest).HasMaxLength(32);
        code.Property(x => x.Version).IsRowVersion();

        var org = model.Entity<Organization>();
        org.ToTable("Organizations");
        org.Property(x => x.Name).HasMaxLength(200).IsRequired();
        org.Property(x => x.NormalizedName).HasMaxLength(200).IsRequired();
        org.Property(x => x.Tin).HasMaxLength(64).IsRequired();
        org.Property(x => x.NormalizedTin).HasMaxLength(64).IsRequired();
        org.HasIndex(x => x.NormalizedTin).IsUnique();
        org.HasIndex(x => new { x.NormalizedName, x.Id });
        org.Property(x => x.Version).IsRowVersion();

        var staffAudit = model.Entity<StaffAuditLog>();
        staffAudit.ToTable("StaffAuditLogs");
        staffAudit.Property(x => x.Action).HasMaxLength(100).IsRequired();
        staffAudit.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        staffAudit.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
        staffAudit.Property(x => x.ChangesJson).IsRequired();
        staffAudit.HasIndex(x => new { x.OccurredAt, x.Id });
    }
}
