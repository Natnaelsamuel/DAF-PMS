using System.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class RoleStore(IdentityDatabase identity, CompanyDatabases companies,
    ICurrentContext current, RoleAccess access, TimeProvider clock) : IRoleStore
{
    public async Task<RoleView[]> ListAsync(RoleArea area, int page, CancellationToken ct)
    {
        if (area == RoleArea.Staff)
        {
            return await ListAsync<StaffRole>(identity, page, ct);
        }
        await using var company = companies.Open(current);
        return await ListAsync<CompanyRole>(company, page, ct);
    }

    private static Task<RoleView[]> ListAsync<TRole>(DbContext db, int page, CancellationToken ct)
        where TRole : Role =>
        db.Set<TRole>().AsNoTracking().OrderBy(role => role.NormalizedName).ThenBy(role => role.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(role => new RoleView(role.Id, role.Name, role.Permissions, role.Version))
            .ToArrayAsync(ct);

    public async Task<RoleResult> WriteAsync(RoleChange change, CancellationToken ct)
    {
        // Serialize permission checks, assignment changes and security-stamp updates together.
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var actor = await ActorAsync(change.Area, ct);
            if (actor is null)
            {
                return new(RoleError.Forbidden);
            }

            var grants = (await access.ResolveAsync(actor, ct)).ToHashSet(StringComparer.Ordinal);
            await using var company = change.Area == RoleArea.Company ? companies.Open(current) : null;
            var result = company is null
                ? await ApplyAsync<StaffRole, StaffAssignment>(identity, change, actor, grants, ct)
                : await ApplyAsync<CompanyRole, CompanyAssignment>(company, change, actor, grants, ct);
            if (result.Error != RoleError.None)
            {
                return new(result.Error);
            }

            if (!result.Changed)
            {
                return result.Role is null ? new() : new(Role: RoleView.From(result.Role));
            }
            if (company is not null)
            {
                company.Set<CompanyAuditLog>().Add(CompanyAuditLog.Record(
                    actor.AccountId, AuditAction(change), "CompanyRole",
                    (result.Role?.Id ?? change.RoleId ?? Guid.Empty).ToString(),
                    AuditDetails(change), clock.GetUtcNow()));
                await company.SaveChangesAsync(ct);
            }
            else
            {
                identity.StaffAuditLogs.Add(StaffAuditLog.Record(
                    actor.AccountId, AuditAction(change), "StaffRole",
                    (result.Role?.Id ?? change.RoleId ?? Guid.Empty).ToString(),
                    AuditDetails(change), clock.GetUtcNow()));
            }
            await identity.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            // The generated row version is available only after the write.
            return result.Role is null ? new() : new(Role: RoleView.From(result.Role));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(RoleError.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 1205 })
        {
            return new(RoleError.Conflict);
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            return new(RoleError.Conflict);
        }
    }

    private sealed record PendingChange(RoleError Error = RoleError.None, Role? Role = null, bool Changed = true);

    private async Task<Principal?> ActorAsync(RoleArea area, CancellationToken ct)
    {
        var actor = await identity.Users.SingleOrDefaultAsync(x =>
            x.Id == current.UserId && !x.Disabled && x.EmailConfirmed && !x.MustChangePassword, ct);
        if (actor is null || actor.IsPlatformStaff != (area == RoleArea.Staff))
        {
            return null;
        }

        if (actor.IsPlatformStaff)
        {
            return new(actor.Id, Guid.Empty, null, null, false, actor.IsBootstrapAdministrator, true);
        }

        var grant = await identity.ActiveGrants(clock.GetUtcNow()).SingleOrDefaultAsync(x =>
            x.AccountId == actor.Id && x.OrganizationId == current.OrganizationId, ct);
        return grant is null ? null : new(actor.Id, Guid.Empty, grant.OrganizationId, grant.Id, false, false, false);
    }

    private async Task<PendingChange> ApplyAsync<TRole, TAssignment>(DbContext db, RoleChange change,
        Principal actor, HashSet<string> grants, CancellationToken ct)
        where TRole : Role, new() where TAssignment : RoleAssignment, new()
    {
        var roles = db.Set<TRole>();
        var links = db.Set<TAssignment>();
        var role = change.RoleId.HasValue
            ? await roles.SingleOrDefaultAsync(x => x.Id == change.RoleId, ct)
            : new TRole();

        if (role is null)
        {
            return new(RoleError.Missing);
        }
        if (!change.Allowed(grants, role))
        {
            return new(RoleError.Forbidden);
        }

        if (change.MemberId is { } member)
        {
            var account = await MemberAsync(change.Area, member, ct);
            if (account is null)
            {
                return new(RoleError.Missing);
            }
            if (account.Id == actor.AccountId)
            {
                return new(RoleError.Forbidden);
            }

            var link = await links.SingleOrDefaultAsync(x => x.RoleId == role.Id && x.MemberId == member, ct);
            if (link is null && !change.Remove)
            {
                var added = new TAssignment();
                added.Assign(role.Id, member);
                links.Add(added);
                account.RolesChanged();
            }
            else if (link is not null && change.Remove)
            {
                links.Remove(link);
                account.RolesChanged();
            }
            else
            {
                return new(Changed: false);
            }
            return new();
        }

        if (change.RoleId.HasValue)
        {
            var members = await links.Where(x => x.RoleId == role.Id).Select(x => x.MemberId).ToArrayAsync(ct);
            var error = change.CheckEdit(role, actor.GrantId ?? actor.AccountId, members);
            if (error != RoleError.None)
            {
                return new(error);
            }
            if (change.Unchanged(role))
            {
                return new(Role: role, Changed: false);
            }

            var accounts = change.Area == RoleArea.Staff
                ? identity.Users.Where(x => x.IsPlatformStaff && members.Contains(x.Id))
                : from grant in identity.Grants
                  join user in identity.Users on grant.AccountId equals user.Id
                  where grant.OrganizationId == current.OrganizationId && members.Contains(grant.Id)
                  select user;
            foreach (var account in await accounts.ToArrayAsync(ct))
            {
                account.RolesChanged();
            }
        }

        role.Define(change.Name, change.Codes);
        if (!change.RoleId.HasValue)
        {
            roles.Add(role);
        }

        return new(Role: role);
    }

    private static string AuditAction(RoleChange change) =>
        change.MemberId.HasValue
            ? change.Remove ? "role.revoked" : "role.assigned"
            : change.RoleId.HasValue ? "role.updated" : "role.created";

    private static Dictionary<string, object?> AuditDetails(RoleChange change) =>
        change.MemberId.HasValue
            ? new Dictionary<string, object?> { ["memberId"] = change.MemberId }
            : new Dictionary<string, object?> { ["name"] = change.Name, ["permissions"] = change.Codes };

    private Task<Account?> MemberAsync(RoleArea area, Guid member, CancellationToken ct) =>
        area == RoleArea.Staff
            ? identity.Users.SingleOrDefaultAsync(x => x.Id == member && x.IsPlatformStaff, ct)
            : (from grant in identity.Grants
               join user in identity.Users on grant.AccountId equals user.Id
               where grant.OrganizationId == current.OrganizationId && grant.Id == member && !user.IsPlatformStaff
               select user).SingleOrDefaultAsync(ct);
}
