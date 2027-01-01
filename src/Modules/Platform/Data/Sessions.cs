using System.Security.Cryptography;
using System.Text;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class Sessions(IdentityDatabase db, TimeProvider clock, SignInSettings settings,
    RoleAccess roles) : ISessions
{
    public Credentials Start(Account account, Guid? grantId)
    {
        var session = new Session(account.Id, grantId, account.SecurityStamp!,
            clock.GetUtcNow().AddDays(settings.RefreshDays));
        db.Sessions.Add(session);
        return Rotate(session, account.MustChangePassword);
    }

    public async Task<Principal?> AuthenticateAsync(string access, CancellationToken ct)
    {
        var hash = Hash(access);
        var now = clock.GetUtcNow();
        var active = db.ActiveGrants(now);
        var principal = await (
            from session in db.Sessions.AsNoTracking()
            join user in db.Users on session.AccountId equals user.Id
            where session.AccessHash == hash && session.RevokedAt == null && session.AccessUntil > now
                  && session.SecurityStamp == user.SecurityStamp && !user.Disabled && user.EmailConfirmed
                  && (session.GrantId == null || active.Any(g =>
                      g.AccountId == user.Id && g.Id == session.GrantId))
            select new Principal(user.Id, session.Id,
                db.Grants.Where(g => g.AccountId == user.Id && g.Id == session.GrantId && !g.Disabled)
                    .Select(g => (Guid?)g.OrganizationId).SingleOrDefault(),
                session.GrantId, user.MustChangePassword, user.IsBootstrapAdministrator, user.IsPlatformStaff)
        ).SingleOrDefaultAsync(ct);
        return principal is null ? null : principal with { Granted = await roles.ResolveAsync(principal, ct) };
    }

    public async Task<Credentials?> RefreshAsync(string refresh, CancellationToken ct)
    {
        var hash = Hash(refresh);
        // Lock the family before rotation. A competing request must observe the spent token.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        var session = await db.Sessions
            .FromSql($"SELECT * FROM [platform].[Sessions] WITH (UPDLOCK) WHERE [RefreshHash] = {hash}")
            .SingleOrDefaultAsync(ct);
        Credentials? result = null;
        if (session is null)
        {
            var spent = await db.Spent.FindAsync([hash], ct);
            if (spent is not null)
            {
                var family = await db.Sessions
                    .FromSql($"SELECT * FROM [platform].[Sessions] WITH (UPDLOCK) WHERE [Id] = {spent.SessionId}")
                    .SingleAsync(ct);
                family.Revoke(clock.GetUtcNow());
            }
        }
        else
        {
            var user = await db.Users.SingleAsync(u => u.Id == session.AccountId, ct);
            var grantActive = !session.GrantId.HasValue || await db.ActiveGrants(clock.GetUtcNow()).AnyAsync(g =>
                g.AccountId == user.Id && g.Id == session.GrantId, ct);
            if (session.Active(user.SecurityStamp, clock.GetUtcNow()) && !user.Disabled && user.EmailConfirmed && grantActive)
            {
                db.Spent.Add(new SpentRefresh(hash, session.Id));
                result = Rotate(session, user.MustChangePassword);
            }
        }

        await db.SaveChangesAsync(ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
        return result;
    }

    public async Task LogoutAsync(Guid user, Guid session, CancellationToken ct)
    {
        var current = await db.Sessions.SingleOrDefaultAsync(s => s.Id == session && s.AccountId == user, ct);
        if (current is null)
        {
            return;
        }
        current.Revoke(clock.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await db.Entry(current).ReloadAsync(ct);
            current.Revoke(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<SessionView?> DescribeAsync(Guid user, Guid session, string[] permissions, int page,
        CancellationToken ct)
    {
        var current = await (
            from s in db.Sessions
            join account in db.Users on s.AccountId equals account.Id
            where s.AccountId == user && s.Id == session && s.RevokedAt == null
            select new { account.Email, account.IsPlatformStaff, s.GrantId }
        ).SingleOrDefaultAsync(ct);
        if (current is null)
        {
            return null;
        }
        if (current.IsPlatformStaff)
        {
            return new SessionView(current.Email!, true, permissions, null, [], false);
        }

        var memberships =
            from grant in db.ActiveGrants(clock.GetUtcNow())
            join company in db.Organizations on grant.OrganizationId equals company.Id
            where grant.AccountId == user
            orderby company.NormalizedName, grant.Id
            select new { grant.Id, company.Name };
        // The active membership may be outside the requested page.
        CompanyChoice? active = null;
        if (current.GrantId is { } id)
        {
            active = await memberships.Where(m => m.Id == id)
                .Select(m => new CompanyChoice(m.Id, m.Name)).SingleOrDefaultAsync(ct);
            if (active is null)
            {
                return null;
            }
        }
        var choices = await memberships.Skip((page - 1) * 50).Take(51)
            .Select(m => new CompanyChoice(m.Id, m.Name)).ToArrayAsync(ct);
        return new SessionView(current.Email!, false, permissions, active, choices.Take(50).ToArray(), choices.Length > 50);
    }

    public Task<Guid[]> MembershipsAsync(Guid user, int page, CancellationToken ct) =>
        db.ActiveGrants(clock.GetUtcNow()).Where(x => x.AccountId == user)
            .OrderBy(x => x.Id)
            .Skip((page - 1) * 50).Take(50).Select(x => x.Id).ToArrayAsync(ct);

    private Credentials Rotate(Session session, bool mustChange)
    {
        var access = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        session.Rotate(Hash(access), Hash(refresh), clock.GetUtcNow().AddMinutes(settings.AccessMinutes));
        return new Credentials(access, refresh, session.AccessUntil, session.RefreshUntil, mustChange)
        {
            SessionId = session.Id
        };
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
