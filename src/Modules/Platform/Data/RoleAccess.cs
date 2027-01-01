using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace DafPms.Modules.Platform.Data;

internal sealed class CompanyDatabases(IdentityDatabase identity, IEnumerable<IInterceptor> interceptors)
{
    public CompanyRolesDatabase Open(ICurrentContext current)
    {
        var options = new DbContextOptionsBuilder<CompanyRolesDatabase>()
            .UseSqlServer(identity.Database.GetDbConnection(),
                sql => sql.MigrationsHistoryTable("__CompanyRoleMigrations", "platform"))
            .AddInterceptors(interceptors).Options;
        var company = new CompanyRolesDatabase(options, current);
        if (identity.Database.CurrentTransaction is { } transaction)
        {
            company.Database.UseTransaction(transaction.GetDbTransaction());
        }
        return company;
    }
}

internal sealed class RoleAccess(IdentityDatabase identity, CompanyDatabases companies)
{
    public async Task<string[]> ResolveAsync(Principal user, CancellationToken ct)
    {
        if (user.MustChangePassword)
        {
            return [];
        }

        if (user.PlatformStaff)
        {
            if (user.PlatformAdministrator)
            {
                // New permissions must be consciously granted to the first administrator.
                return [Permissions.Health, Permissions.ReadStaffRoles, Permissions.ManageStaffRoles,
                    Permissions.AssignStaffRoles, Permissions.ReadOrganizations, Permissions.ManageOrganizations,
                    Permissions.ReadStaffUsers, Permissions.ManageStaffUsers, Permissions.ReadStaffAudit,
                    Permissions.ReviewRegistrations, Permissions.ConfigureRegistration,
                    Permissions.ManagePlans, Permissions.ManageSubscriptions];
            }

            return await ResolveAsync<StaffRole, StaffAssignment>(identity, user.AccountId, RoleArea.Staff, ct);
        }

        if (user.OrganizationId is not { } organization || user.GrantId is not { } grant)
        {
            return [];
        }

        await using var db = companies.Open(new RoleScope(organization));
        return await ResolveAsync<CompanyRole, CompanyAssignment>(db, grant, RoleArea.Company, ct);
    }

    private static async Task<string[]> ResolveAsync<TRole, TAssignment>(
        DbContext db, Guid member, RoleArea area, CancellationToken ct)
        where TRole : Role where TAssignment : RoleAssignment
    {
        var permissions = await (
            from assignment in db.Set<TAssignment>()
            join role in db.Set<TRole>() on assignment.RoleId equals role.Id
            where assignment.MemberId == member
            select role.Permissions
        ).ToListAsync(ct);

        return permissions.SelectMany(values => values)
            .Intersect(Permissions.Delegable(area), StringComparer.Ordinal).ToArray();
    }
}
