using System.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class OrganizationStore(IdentityDatabase identity, ICurrentContext current, TimeProvider clock)
    : IOrganizationStore
{
    public Task<OrganizationView[]> ListAsync(int page, CancellationToken ct) =>
        identity.Organizations.AsNoTracking()
            .OrderBy(x => x.NormalizedName).ThenBy(x => x.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(x => new OrganizationView(x.Id, x.Name, x.Tin, x.Status.ToString(), x.CreatedAt, x.UpdatedAt, x.Version))
            .ToArrayAsync(ct);

    public async Task<OrganizationView?> GetAsync(Guid id, CancellationToken ct)
    {
        var org = await identity.Organizations.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, ct);
        if (org is null) return null;
        var today = Organization.Today(clock.GetUtcNow());
        var view = OrganizationView.From(org);
        if (current.Permissions.Contains(Permissions.ManageSubscriptions))
        {
            var plan = await identity.Plans.AsNoTracking().SingleOrDefaultAsync(p => p.Id == org.PlanId, ct);
            var used = await identity.Grants.CountAsync(g => g.OrganizationId == id && !g.Disabled, ct);
            view = view with { Subscription = new SubscriptionView(id, org.Name, org.SubscriptionStatus(today),
                org.PlanId, plan?.Name, org.RenewalDate, used, plan?.MaxUsers, org.Version, org.Suspended) };
        }
        if (current.Permissions.Contains(Permissions.ReviewRegistrations))
        {
            var source = await (from entry in identity.Registrations.AsNoTracking()
                join user in identity.Users on entry.SubmitterId equals user.Id
                where entry.ApprovedOrganizationId == id
                select new { Entry = entry, user.Email }).SingleOrDefaultAsync(ct);
            if (source is not null)
                view = view with { Application = OnboardingStore.Application(source.Entry, source.Email!, null, null, today) };
        }
        return view;
    }

    public async Task<OrganizationResult> CreateAsync(string name, string tin, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var org = Organization.Create(name, tin, now);
        identity.Organizations.Add(org);
        identity.StaffAuditLogs.Add(StaffAuditLog.Record(
            current.UserId, "organization.created", "Organization", org.Id.ToString(),
            new Dictionary<string, object?> { ["status"] = org.Status.ToString() }, now));
        try
        {
            await identity.SaveChangesAsync(ct);
            return new(Organization: OrganizationView.From(org));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
    }

    public async Task<OrganizationResult> UpdateAsync(Guid id, string name, string tin, byte[] version, CancellationToken ct)
    {
        var org = await identity.Organizations.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (org is null)
        {
            return new(PlatformError.Missing);
        }

        if (!org.Version.SequenceEqual(version))
        {
            return new(PlatformError.Conflict);
        }

        var now = clock.GetUtcNow();
        var changes = new Dictionary<string, object?>
        {
            ["nameChanged"] = org.Name != name,
            ["taxIdentifierChanged"] = org.Tin != tin
        };
        org.Update(name, tin, now);
        identity.Entry(org).Property(x => x.Version).OriginalValue = version;
        identity.StaffAuditLogs.Add(StaffAuditLog.Record(
            current.UserId, "organization.updated", "Organization", org.Id.ToString(),
            changes, now));
        try
        {
            await identity.SaveChangesAsync(ct);
            return new(Organization: OrganizationView.From(org));
        }
        catch (DbUpdateConcurrencyException)
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
    }

    public async Task<OrganizationResult> SetStatusAsync(Guid id, bool deactivate, byte[] version, CancellationToken ct)
    {
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var org = await identity.Organizations.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (org is null)
        {
            return new(PlatformError.Missing);
        }

        if (!org.Version.SequenceEqual(version))
        {
            return new(PlatformError.Conflict);
        }

        var now = clock.GetUtcNow();
        var changed = deactivate ? org.Deactivate(now) : org.Reactivate(now);
        if (!changed)
        {
            return new(Organization: OrganizationView.From(org));
        }

        identity.Entry(org).Property(x => x.Version).OriginalValue = version;
        if (deactivate)
        {
            var sessions = await (
                from session in identity.Sessions
                join grant in identity.Grants on session.GrantId equals grant.Id
                where grant.OrganizationId == org.Id && session.RevokedAt == null
                select session
            ).ToArrayAsync(ct);
            foreach (var session in sessions)
            {
                session.Revoke(now);
            }
        }

        identity.StaffAuditLogs.Add(StaffAuditLog.Record(
            current.UserId, deactivate ? "organization.deactivated" : "organization.reactivated",
            "Organization", org.Id.ToString(),
            new Dictionary<string, object?> { ["status"] = org.Status.ToString() }, now));
        try
        {
            await identity.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }

            return new(Organization: OrganizationView.From(org));
        }
        catch (DbUpdateConcurrencyException)
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
    }
}
