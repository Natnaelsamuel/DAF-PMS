using System.Security.Cryptography;
using System.Text;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DafPms.Modules.Platform.Data;

// Save Identity updates and their related code/session changes in one EF transaction.
internal sealed class AccountStore : UserOnlyStore<Account, IdentityDatabase, Guid>
{
    public AccountStore(IdentityDatabase db) : base(db) => AutoSaveChanges = false;
}

internal sealed class PasswordDecoy(IPasswordHasher<Account> hasher)
{
    private readonly Account _account = new();
    private readonly string _hash = hasher.HashPassword(new Account(), Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    public void Check(string password) => hasher.VerifyHashedPassword(_account, _hash, password);
}

internal sealed class Accounts(IdentityDatabase db, UserManager<Account> users, Sessions sessions,
    TimeProvider clock, SignInSettings settings, ICodeDelivery delivery, PasswordDecoy decoy,
    ILogger<Accounts> logger) : IAccounts
{
    public async Task<bool> BootstrapAsync(string email, string password, CancellationToken ct)
    {
        if (!delivery.Available || await db.Users.AnyAsync(a => a.IsBootstrapAdministrator, ct))
        {
            return false;
        }

        var account = Account.Register(email, bootstrap: true);
        if (!(await users.CreateAsync(account, password)).Succeeded)
        {
            return false;
        }

        try
        {
            await IssueAsync(account, Purpose.Verify, ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The filtered unique index also arbitrates simultaneous bootstrap commands.
            return false;
        }
    }

    public async Task StartRegistrationAsync(string email, CancellationToken ct)
    {
        if (!delivery.Available) return;
        var account = await users.FindByEmailAsync(email);
        if (account is null)
        {
            account = Account.Register(email);
            if (!(await users.CreateAsync(account)).Succeeded) return;
        }
        if (account.Disabled || account.IsPlatformStaff || account.EmailConfirmed || account.PasswordHash is not null) return;
        try
        {
            await IssueAsync(account, Purpose.Register, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return; // A concurrent request issued the code.
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return; // A concurrent request registered the same email.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError("Registration code pickup failed.");
        }
    }

    public Task<bool> CompleteRegistrationAsync(string email, string code, string password, CancellationToken ct) =>
        SaveAsync(async () =>
        {
            var account = await users.FindByEmailAsync(email);
            if (account is null || account.Disabled || account.IsPlatformStaff || account.EmailConfirmed ||
                account.PasswordHash is not null) return false;
            var challenge = await db.Challenges.FindAsync([account.Id], ct);
            if (challenge is null || !challenge.Consume(Purpose.Register, account.SecurityStamp, Digest(code),
                clock.GetUtcNow())) return false;
            if (!(await users.AddPasswordAsync(account, password)).Succeeded) return false;
            account.EmailConfirmed = true;
            return true;
        }, ct);

    public async Task RequestAsync(string email, bool verification, CancellationToken ct)
    {
        var account = await users.FindByEmailAsync(email);
        if (!delivery.Available || account is null || account.Disabled || account.PasswordHash is null ||
            account.EmailConfirmed == verification)
        {
            return;
        }

        try
        {
            await IssueAsync(account, verification ? Purpose.Verify : Purpose.Recover, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A competing request already replaced this code.
            return;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Do not expose account existence or a local filesystem path to the caller.
            logger.LogError("Development code pickup failed. Check local folder permissions.");
        }
    }

    private async Task IssueAsync(Account account, Purpose purpose, CancellationToken ct)
    {
        var challenge = await db.Challenges.FindAsync([account.Id], ct);
        if (challenge is null)
        {
            challenge = new EmailChallenge(account.Id);
            db.Challenges.Add(challenge);
        }

        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        challenge.Issue(purpose, account.SecurityStamp!, Digest(code),
            clock.GetUtcNow().AddMinutes(settings.CodeMinutes), settings.CodeAttempts);
        await db.SaveChangesAsync(ct);
        await delivery.DeliverAsync(account.Email!, code, purpose != Purpose.Recover, ct);
    }

    public Task<bool> ConfirmAsync(string email, string code, string? newPassword, CancellationToken ct) =>
        SaveAsync(async () =>
        {
            var account = await users.FindByEmailAsync(email);
            var verifying = newPassword is null;
            if (account is null || account.Disabled || account.EmailConfirmed == verifying)
            {
                return false;
            }

            var challenge = await db.Challenges.FindAsync([account.Id], ct);
            if (challenge is null || !challenge.Consume(verifying ? Purpose.Verify : Purpose.Recover,
                    account.SecurityStamp, Digest(code), clock.GetUtcNow()))
            {
                return false;
            }

            if (verifying)
            {
                account.EmailConfirmed = true;
                return (await users.UpdateAsync(account)).Succeeded;
            }

            if (await users.CheckPasswordAsync(account, newPassword!))
            {
                return false;
            }

            // Only issue Identity's internal reset token after the single-use challenge succeeds.
            var token = await users.GeneratePasswordResetTokenAsync(account);
            if (!(await users.ResetPasswordAsync(account, token, newPassword!)).Succeeded)
            {
                return false;
            }
            account.PasswordReplaced();
            return true;
        }, ct);

    public async Task<Credentials?> LoginAsync(string email, string password, Guid? grant, CancellationToken ct)
    {
        // Keep the membership and organization active until the new session is saved.
        await using var transaction = grant.HasValue && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct) : null;
        var result = await SaveAsync<Credentials?>(async () =>
        {
            var account = await users.FindByEmailAsync(email);
            if (account is null || account.Disabled || !account.EmailConfirmed || await users.IsLockedOutAsync(account))
            {
                decoy.Check(password);
                return null;
            }

            if (!await CheckPasswordAsync(account, password))
            {
                return null;
            }

            if (grant.HasValue && (account.MustChangePassword || account.IsPlatformStaff ||
                !await db.ActiveGrants(clock.GetUtcNow()).AnyAsync(g => g.AccountId == account.Id && g.Id == grant, ct)))
            {
                return null;
            }

            return sessions.Start(account, grant);
        }, ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
        return result;
    }

    public Task<bool> ChangeAsync(Guid user, Guid session, string current, string replacement, CancellationToken ct) =>
        SaveAsync(async () =>
        {
            var account = await db.Users.FindAsync([user], ct);
            var active = await db.Sessions.FindAsync([session], ct);
            if (account is null || account.Disabled || !account.EmailConfirmed ||
                active is null || active.AccountId != user || active.AccessUntil <= clock.GetUtcNow() ||
                !active.Active(account.SecurityStamp, clock.GetUtcNow()) || await users.IsLockedOutAsync(account) ||
                !await CheckPasswordAsync(account, current))
            {
                return false;
            }

            if (!(await users.ChangePasswordAsync(account, current, replacement)).Succeeded)
            {
                return false;
            }

            account.PasswordReplaced();
            return true;
        }, ct);

    private async Task<bool> CheckPasswordAsync(Account account, string password)
    {
        if (!await users.CheckPasswordAsync(account, password))
        {
            await users.AccessFailedAsync(account);
            return false;
        }

        return (await users.ResetAccessFailedCountAsync(account)).Succeeded;
    }

    // A stale row version must never let two requests use a code or lose a failed attempt.
    private async Task<T> SaveAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var result = await operation();
            try
            {
                await db.SaveChangesAsync(ct);
                return result;
            }
            catch (DbUpdateConcurrencyException) when (attempt < settings.LoginAttempts)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private static byte[] Digest(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));
}
