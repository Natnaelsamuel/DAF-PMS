using System.Data;
using System.Security.Cryptography;
using System.Text;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DafPms.Modules.Platform.Data;

internal sealed class UserStore(IdentityDatabase identity, CompanyDatabases companies,
    UserManager<Account> users, ICurrentContext current, TimeProvider clock,
    SignInSettings settings, ICodeDelivery delivery, ILogger<UserStore> logger) : IUserStore
{
    public Task<CompanyUserView[]> ListCompanyAsync(int page, CancellationToken ct) =>
        (from grant in identity.Grants.AsNoTracking()
         join user in identity.Users.AsNoTracking() on grant.AccountId equals user.Id
         where grant.OrganizationId == current.OrganizationId && !user.IsPlatformStaff
         orderby user.NormalizedEmail, grant.Id
         select new CompanyUserView(grant.Id, user.Email!, user.EmailConfirmed, grant.Disabled || user.Disabled, user.MustChangePassword))
        .Skip((page - 1) * 50).Take(50).ToArrayAsync(ct);

    public async Task<CompanyUserResult> ProvisionCompanyAsync(string email, string? temporaryPassword, CancellationToken ct)
    {
        var orgId = current.OrganizationId;
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            if (!await SubscriptionAccess.CanAddAsync(identity, orgId, clock.GetUtcNow(), ct))
                return new(PlatformError.Capacity);
            var existing = await users.FindByEmailAsync(email);
            Account account;
            string? verificationCode = null;
            if (existing is null)
            {
                if (temporaryPassword is null || !delivery.Available)
                {
                    return new(PlatformError.Invalid);
                }

                account = Account.Provision(email, platformStaff: false);
                var created = await users.CreateAsync(account, temporaryPassword);
                if (!created.Succeeded)
                {
                    return new(PlatformError.Invalid);
                }

                verificationCode = IssueVerification(account);
            }
            else
            {
                if (existing.IsPlatformStaff || existing.PasswordHash is null)
                {
                    return new(PlatformError.Invalid);
                }

                if (await identity.Grants.AnyAsync(g => g.AccountId == existing.Id && g.OrganizationId == orgId, ct))
                {
                    return new(PlatformError.Conflict);
                }

                account = existing;
            }

            var grant = new LoginGrant(account.Id, orgId);
            identity.Grants.Add(grant);

            await using var company = companies.Open(current);
            company.Set<CompanyAuditLog>().Add(CompanyAuditLog.Record(
                current.UserId, "user.provisioned", "LoginGrant", grant.Id.ToString(),
                new Dictionary<string, object?> { ["newAccount"] = existing is null },
                clock.GetUtcNow()));

            await identity.SaveChangesAsync(ct);
            await company.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }

            if (verificationCode is not null)
            {
                await DeliverAsync(account, verificationCode, ct);
            }

            return new(User: new CompanyUserView(grant.Id, account.Email!, account.EmailConfirmed,
                grant.Disabled || account.Disabled, account.MustChangePassword));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
    }

    public async Task<PlatformError> SetCompanyUserDisabledAsync(Guid membershipId, bool disable, CancellationToken ct)
    {
        var orgId = current.OrganizationId;
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        if (!disable) await SubscriptionAccess.LockAsync(identity, orgId, ct);
        var row = await (
            from grant in identity.Grants
            join user in identity.Users on grant.AccountId equals user.Id
            where grant.OrganizationId == orgId && grant.Id == membershipId && !user.IsPlatformStaff
            select new { Grant = grant, User = user }
        ).SingleOrDefaultAsync(ct);

        if (row is null)
        {
            return PlatformError.Missing;
        }

        if (row.User.Id == current.UserId)
        {
            return PlatformError.Forbidden;
        }

        if (row.Grant.Disabled == disable)
        {
            return PlatformError.None;
        }

        if (disable)
        {
            row.Grant.Disable();
            var now = clock.GetUtcNow();
            var sessions = await identity.Sessions
                .Where(s => s.GrantId == row.Grant.Id && s.RevokedAt == null)
                .ToArrayAsync(ct);
            foreach (var session in sessions)
            {
                session.Revoke(now);
            }
        }
        else
        {
            if (!await SubscriptionAccess.CanAddAsync(identity, orgId, clock.GetUtcNow(), ct))
                return PlatformError.Capacity;
            row.Grant.Reactivate();
        }

        await using var company = companies.Open(current);
        company.Set<CompanyAuditLog>().Add(CompanyAuditLog.Record(
            current.UserId, disable ? "user.disabled" : "user.reactivated", "LoginGrant", row.Grant.Id.ToString(),
            new Dictionary<string, object?> { ["disabled"] = disable }, clock.GetUtcNow()));

        await identity.SaveChangesAsync(ct);
        await company.SaveChangesAsync(ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        return PlatformError.None;
    }

    public Task<StaffUserView[]> ListStaffAsync(int page, CancellationToken ct) =>
        identity.Users.AsNoTracking()
            .Where(u => u.IsPlatformStaff)
            .OrderBy(u => u.NormalizedEmail).ThenBy(u => u.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(u => new StaffUserView(u.Id, u.Email!, u.EmailConfirmed, u.Disabled, u.MustChangePassword, u.IsBootstrapAdministrator))
            .ToArrayAsync(ct);

    public async Task<StaffUserResult> ProvisionStaffAsync(string email, string temporaryPassword, CancellationToken ct)
    {
        if (!delivery.Available)
        {
            return new(PlatformError.Invalid);
        }

        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            if (await users.FindByEmailAsync(email) is not null)
            {
                return new(PlatformError.Conflict);
            }

            var account = Account.Provision(email, platformStaff: true);
            if (!(await users.CreateAsync(account, temporaryPassword)).Succeeded)
            {
                return new(PlatformError.Invalid);
            }

            var code = IssueVerification(account);
            identity.StaffAuditLogs.Add(StaffAuditLog.Record(
                current.UserId, "staffuser.provisioned", "Account", account.Id.ToString(),
                null, clock.GetUtcNow()));

            await identity.SaveChangesAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }

            await DeliverAsync(account, code, ct);
            return new(User: new StaffUserView(account.Id, account.Email!, account.EmailConfirmed,
                account.Disabled, account.MustChangePassword, account.IsBootstrapAdministrator));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            identity.ChangeTracker.Clear();
            return new(PlatformError.Conflict);
        }
    }

    public async Task<PlatformError> SetStaffUserDisabledAsync(Guid accountId, bool disable, CancellationToken ct)
    {
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var account = await identity.Users.SingleOrDefaultAsync(u => u.Id == accountId && u.IsPlatformStaff, ct);
        if (account is null)
        {
            return PlatformError.Missing;
        }

        if (account.Id == current.UserId || (disable && account.IsBootstrapAdministrator))
        {
            return PlatformError.Forbidden;
        }

        if (account.Disabled == disable)
        {
            return PlatformError.None;
        }

        if (disable)
        {
            account.Disable();
        }
        else
        {
            account.Reactivate();
        }

        identity.StaffAuditLogs.Add(StaffAuditLog.Record(
            current.UserId, disable ? "staffuser.disabled" : "staffuser.reactivated", "Account", account.Id.ToString(),
            new Dictionary<string, object?> { ["disabled"] = disable }, clock.GetUtcNow()));

        await identity.SaveChangesAsync(ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        return PlatformError.None;
    }

    private async Task DeliverAsync(Account account, string code, CancellationToken ct)
    {
        try
        {
            await delivery.DeliverAsync(account.Email!, code, verification: true, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The account is already committed. A new code can be requested after fixing pickup.
            logger.LogError("Verification pickup failed after provisioning. Request another code.");
        }
    }

    private string IssueVerification(Account account)
    {
        var challenge = new EmailChallenge(account.Id);
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        challenge.Issue(Purpose.Verify, account.SecurityStamp!,
            SHA256.HashData(Encoding.UTF8.GetBytes(code)),
            clock.GetUtcNow().AddMinutes(settings.CodeMinutes), settings.CodeAttempts);
        identity.Challenges.Add(challenge);
        return code;
    }
}
