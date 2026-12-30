using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace DafPms.Shared.Data;

public abstract class OrganizationDbContext : DbContext
{
    private const string Owner = nameof(IOrganizationOwned.OrganizationId);

    protected OrganizationDbContext(DbContextOptions options, ICurrentContext current)
        : base(options)
    {
        CurrentOrganizationId = current.OrganizationId;
        if (CurrentOrganizationId == Guid.Empty)
        {
            throw new InvalidOperationException("An organization context is required.");
        }

        // Stamp before EF snapshots keys, including the organization part of composite keys.
        ChangeTracker.Tracking += CheckOwner;
    }

    public Guid CurrentOrganizationId { get; }

    protected abstract void ConfigureModule(ModelBuilder modelBuilder);

    protected sealed override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(OrganizationQueryGuard.Instance);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureModule(modelBuilder);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToArray())
        {
            if (!OrganizationModel.IsScoped(entity) || entity.BaseType is not null)
            {
                continue;
            }

            var builder = modelBuilder.Entity(entity.ClrType);
            // Include the scope in UPDATE/DELETE predicates, even for disconnected entities.
            builder.Property<Guid>(Owner).IsConcurrencyToken().ValueGeneratedNever();

            // EF replaces the context access with a per-query parameter in the cached model.
            var row = Expression.Parameter(entity.ClrType, "row");
            var predicate = Expression.Equal(
                Expression.Property(row, Owner),
                Expression.Property(Expression.Constant(this), nameof(CurrentOrganizationId)));
            builder.HasQueryFilter("Organization", Expression.Lambda(predicate, row));
        }

        OrganizationModel.Validate(modelBuilder.Model);
    }

    public sealed override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public sealed override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void CheckOwner(object? sender, EntityTrackingEventArgs args)
    {
        if (args.Entry.Entity is not IOrganizationOwned entity)
        {
            return;
        }

        if (args.State == EntityState.Added && entity.OrganizationId == Guid.Empty)
        {
            args.Entry.Property(Owner).CurrentValue = CurrentOrganizationId;
        }
        else if (entity.OrganizationId != CurrentOrganizationId)
        {
            throw new InvalidOperationException("Cannot track a record outside the current organization.");
        }
    }

    private void ValidateChanges()
    {
        foreach (var entry in ChangeTracker.Entries<IOrganizationOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var owner = entry.Property(Owner);
            if (entry.Entity.OrganizationId != CurrentOrganizationId ||
                (entry.State != EntityState.Added && !Equals(owner.OriginalValue, CurrentOrganizationId)))
            {
                throw new InvalidOperationException("The organization of a record cannot be changed.");
            }

            if (entry.State == EntityState.Modified)
            {
                // Update(disconnectedEntity) marks all non-key properties modified.
                owner.IsModified = false;
            }
        }
    }
}
