using DafPms.Host;
using DafPms.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public partial class OrganizationIsolationTests : IAsyncLifetime
{
    private readonly IsolationDatabase _store = new();
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => new(_store.InitializeAsync(Cancellation));
    public ValueTask DisposeAsync() => _store.DisposeAsync();

    [Fact]
    public async Task FiltersBothTypesForEachContextAndPreservesOtherFilters()
    {
        await using var first = _store.Open(_store.First);
        await using var second = _store.Open(_store.Second);
        Assert.Same(first.Model, second.Model);
        first.Add(new ProbeChild { ParentId = _store.FirstParent, Archived = true });
        await first.SaveChangesAsync(Cancellation);
        first.ChangeTracker.Clear();

        var parents = await first.Set<ProbeParent>().AsNoTracking().ToListAsync(Cancellation);
        Assert.Equal(_store.FirstParent, Assert.Single(parents).Id);
        Assert.Equal(_store.FirstChild, (await first.Set<ProbeChild>().SingleAsync(Cancellation)).Id);
        Assert.Equal(_store.SecondChild, (await second.Set<ProbeChild>().SingleAsync(Cancellation)).Id);
        Assert.Null(await first.FindAsync<ProbeParent>([_store.SecondParent], Cancellation));
        Assert.Null(await second.Set<ProbeChild>().SingleOrDefaultAsync(
            row => row.Id == _store.FirstChild, Cancellation));
    }

    [Fact]
    public async Task CannotDisableOwnershipFiltersOrReassignWithABulkUpdate()
    {
        await using var db = _store.Open(_store.First);
        var rows = db.Set<ProbeChild>();
        var suppressed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            rows.IgnoreQueryFilters().AsNoTracking().ToListAsync(Cancellation));
        Assert.Contains("IgnoreQueryFilters", suppressed.Message);
        var changed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            rows.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.OrganizationId, _store.Second),
                Cancellation));
        Assert.Contains("ExecuteUpdate", changed.Message);
        Assert.Equal(_store.FirstChild, (await rows.SingleAsync(Cancellation)).Id);
    }

    [Fact]
    public void StampsInsertsAndAllowsLocalUpdateAndDelete()
    {
        using var db = _store.Open(_store.First);
        var row = new ProbeChild { ParentId = _store.FirstParent };
        db.Add(row);
        db.SaveChanges();
        Assert.Equal(_store.First, row.OrganizationId);
        row.Label = "Revised";
        db.SaveChanges();
        db.ChangeTracker.Clear();
        var persisted = db.Set<ProbeChild>().Single(child => child.Id == row.Id);
        Assert.Equal("Revised", persisted.Label);
        db.Remove(persisted);
        db.SaveChanges();
        Assert.False(db.Set<ProbeChild>().Any(child => child.Id == row.Id));
    }

    [Fact]
    public async Task RejectsForeignInsertAndChangesToCurrentOrOriginalOwner()
    {
        await using var db = _store.Open(_store.First);
        Assert.Throws<InvalidOperationException>(() => db.Add(new ProbeChild
        {
            OrganizationId = _store.Second, ParentId = _store.SecondParent
        }));
        db.ChangeTracker.Clear();
        var row = await db.Set<ProbeChild>().SingleAsync(Cancellation);
        row.OrganizationId = _store.Second;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
        db.ChangeTracker.Clear();
        var persisted = db.Set<ProbeChild>().Single();
        db.Entry(persisted).Property(child => child.OrganizationId).OriginalValue = _store.Second;
        persisted.Label = "Edited";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DetachedWritesCannotTargetAnotherOrganizationsId(bool delete)
    {
        await using var db = _store.Open(_store.First);
        var detached = new ProbeChild
        {
            Id = _store.SecondChild, OrganizationId = _store.First,
            ParentId = _store.FirstParent, Label = "Edited"
        };
        if (delete)
        {
            db.Remove(detached);
        }
        else
        {
            db.Update(detached);
        }

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync(Cancellation));
        await using var other = _store.Open(_store.Second);
        var unchanged = await other.Set<ProbeChild>().SingleAsync(Cancellation);
        Assert.Equal("Original", unchanged.Label);
        Assert.Equal(_store.SecondParent, unchanged.ParentId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DatabaseBlocksForeignParentOnInsertAndUpdate(bool insert)
    {
        await using var db = _store.Open(_store.First);
        if (insert)
        {
            db.Add(new ProbeChild { ParentId = _store.SecondParent });
        }
        else
        {
            var existing = await db.Set<ProbeChild>().SingleAsync(Cancellation);
            existing.ParentId = _store.SecondParent;
        }

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Cancellation));
        Assert.Equal(547, Assert.IsType<SqlException>(failure.InnerException).Number);
        await using var check = _store.Open(_store.First);
        Assert.Equal(_store.FirstParent, (await check.Set<ProbeChild>().SingleAsync(Cancellation)).ParentId);
    }

    [Fact]
    public async Task RowVersionStillRejectsAStaleLocalWrite()
    {
        await using var db = _store.Open(_store.First);
        await using var stale = _store.Open(_store.First);
        var first = await db.Set<ProbeParent>().SingleAsync(Cancellation);
        var second = await stale.Set<ProbeParent>().SingleAsync(Cancellation);
        first.Code = "A-02";
        await db.SaveChangesAsync(Cancellation);
        second.Code = "A-03";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task JobMustSelectAnOrganizationAndOnlyReadsThatOrganizationsRecords()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var scope = factory.Services.CreateAsyncScope();
        var unbound = scope.ServiceProvider.GetRequiredService<ICurrentContext>();
        Assert.Throws<InvalidOperationException>(() => _store.Open(unbound));

        var runner = factory.Services.GetRequiredService<OrganizationJobRunner>();
        await runner.RunAsync(_store.Second, async (services, cancellation) =>
        {
            var current = services.GetRequiredService<ICurrentContext>();
            Assert.Null(current.UserId);
            Assert.Empty(current.Permissions);
            await using var db = _store.Open(current);
            Assert.Equal(_store.SecondChild, (await db.Set<ProbeChild>().SingleAsync(cancellation)).Id);
        }, Cancellation);
        Assert.Throws<InvalidOperationException>(() => unbound.OrganizationId);
    }
}
