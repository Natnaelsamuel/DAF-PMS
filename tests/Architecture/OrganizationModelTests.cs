using System.Reflection;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using Microsoft.AspNetCore.Identity;
using DafPms.Shared;
using DafPms.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Architecture;

public class OrganizationModelTests
{
    // ModuleTests calls this for every module that references EF. No database is opened.
    internal static void CheckModule(string assemblyName)
    {
        var contexts = Assembly.Load(assemblyName).GetTypes()
            .Where(type => !type.IsAbstract && typeof(DbContext).IsAssignableFrom(type));
        foreach (var type in contexts)
        {
            if (type == typeof(IdentityDatabase))
            {
                CheckIdentityModel();
                continue;
            }

            Assert.True(typeof(OrganizationDbContext).IsAssignableFrom(type),
                $"{type.FullName} must derive from OrganizationDbContext.");
            var builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(type);
            var builder = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
            builder.UseSqlServer();
            using var db = (DbContext)Activator.CreateInstance(type, builder.Options, new ModelScope())!;
            // Validate every mapped type, including those discovered via navigations.
            _ = db.Model;
        }
    }

    private static void CheckIdentityModel()
    {
        using var db = new IdentityDatabase(new DbContextOptionsBuilder<IdentityDatabase>().UseSqlServer().Options);
        Type[] reviewed = [typeof(Account), typeof(LoginGrant), typeof(Session), typeof(SpentRefresh),
            typeof(EmailChallenge), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>),
            typeof(IdentityUserToken<Guid>), typeof(StaffRole), typeof(StaffAssignment),
            typeof(Organization), typeof(StaffAuditLog), typeof(Registration),
            typeof(RegistrationForm), typeof(SubscriptionPlan)];
        var entities = db.Model.GetEntityTypes().ToArray();
        Assert.Equal(reviewed.Length, entities.Length);
        foreach (var entity in entities)
        {
            Assert.Contains(entity.ClrType, reviewed);
            Assert.False(typeof(IOrganizationOwned).IsAssignableFrom(entity.ClrType));
            Assert.Equal("platform", entity.GetSchema());
        }
    }

    [Fact]
    public void UnclassifiedEntitiesFailModelConstruction()
    {
        var failure = InvalidModel(() => new UnclassifiedContext());
        Assert.Contains(nameof(Unclassified), failure.Message);
        Assert.Contains(nameof(IOrganizationOwned), failure.Message);
    }

    [Fact]
    public void AUniqueBusinessIndexMustStartWithTheOrganization()
    {
        var failure = InvalidModel(() => new BadIndexContext());
        Assert.Contains("unique index", failure.Message);
    }

    [Fact]
    public void ForeignKeysMustIncludeTheOrganizationOnBothSides()
    {
        var failure = InvalidModel(() => new BadLinkContext());
        Assert.Contains("OrganizationId on both sides", failure.Message);
    }

    private static InvalidOperationException InvalidModel(Func<DbContext> create) =>
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var db = create();
            _ = db.Model;
        });

    private sealed class ModelScope : ICurrentContext
    {
        public Guid? UserId => null;
        public Guid OrganizationId { get; } = Guid.NewGuid();
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }

    private abstract class ProbeContext() : OrganizationDbContext(
        new DbContextOptionsBuilder().UseSqlServer().Options, new ModelScope());

    private sealed class UnclassifiedContext : ProbeContext
    {
        protected override void ConfigureModule(ModelBuilder builder) => builder.Entity<Unclassified>();
    }

    private sealed class BadIndexContext : ProbeContext
    {
        protected override void ConfigureModule(ModelBuilder builder) =>
            builder.Entity<ScopedRecord>().HasIndex(row => row.Code).IsUnique();
    }

    private sealed class BadLinkContext : ProbeContext
    {
        protected override void ConfigureModule(ModelBuilder builder) =>
            builder.Entity<ScopedRecord>().HasOne<ScopedRecord>().WithMany().HasForeignKey(row => row.ParentId);
    }

    private sealed class Unclassified
    {
        public Guid Id { get; set; }
    }

    private sealed class ScopedRecord : IOrganizationOwned
    {
        public Guid Id { get; set; }
        public Guid OrganizationId { get; set; }
        public Guid? ParentId { get; set; }
        public string Code { get; set; } = "";
    }
}
