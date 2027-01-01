using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class SettingsStore(IdentityDatabase identity, CompanyDatabases companies, ICurrentContext current, TimeProvider clock)
    : ISettingsStore
{
    public async Task<OrganizationSettingsView> GetAsync(CancellationToken ct)
    {
        await using var company = companies.Open(current);
        var row = await company.Set<OrganizationSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        var org = await identity.Organizations.AsNoTracking().SingleAsync(o => o.Id == current.OrganizationId, ct);
        return View(row, org);
    }

    private static OrganizationSettingsView View(OrganizationSettings? row, Organization org) =>
        (row is null ? OrganizationSettingsView.Default : OrganizationSettingsView.From(row)) with
        {
            LegalName = org.Name, OrganizationVersion = org.Version
        };

    public async Task<SettingsResult> UpdateAsync(string displayName, string currency, string language,
        string timeZone, byte[]? version, byte[]? organizationVersion, CancellationToken ct)
    {
        await using var transaction = identity.Database.CurrentTransaction is null
            ? await identity.Database.BeginTransactionAsync(ct) : null;
        var org = await SubscriptionAccess.LockAsync(identity, current.OrganizationId, ct);
        if (org is null) return new(PlatformError.Missing);
        if (organizationVersion is not null && !org.Version.SequenceEqual(organizationVersion))
            return new(PlatformError.Conflict);
        await using var company = companies.Open(current);
        var row = await company.Set<OrganizationSettings>().SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        var changes = new Dictionary<string, object?>();
        void Track(string key, string before, string after)
        {
            if (before != after) changes[key] = new Dictionary<string, object?> { ["before"] = before, ["after"] = after };
        }
        Track("legalName", org.Name, displayName);
        Track("defaultCurrency", row?.DefaultCurrency ?? OrganizationSettings.DefaultCurrencyCode, currency);
        Track("defaultLanguage", row?.DefaultLanguage ?? OrganizationSettings.DefaultLanguageCode, language);
        Track("timeZone", row?.TimeZone ?? OrganizationSettings.DefaultTimeZoneId, timeZone);
        if (row is null)
        {
            if (version is { Length: > 0 })
            {
                return new(PlatformError.Conflict);
            }

            row = new OrganizationSettings();
            row.Apply(displayName, currency, language, timeZone, now);
            company.Set<OrganizationSettings>().Add(row);
        }
        else
        {
            if (version is not { Length: > 0 } || !row.Version.SequenceEqual(version))
            {
                return new(PlatformError.Conflict);
            }

            row.Apply(displayName, currency, language, timeZone, now);
            company.Entry(row).Property(x => x.Version).OriginalValue = version;
        }

        company.Set<CompanyAuditLog>().Add(CompanyAuditLog.Record(
            current.UserId, "settings.updated", "OrganizationSettings", current.OrganizationId.ToString(),
            changes, now));

        try
        {
            if (org.Name != displayName)
            {
                org.Update(displayName, org.Tin, now);
                await identity.SaveChangesAsync(ct);
            }
            await company.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return new(Settings: View(row, org));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(PlatformError.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(PlatformError.Conflict);
        }
    }
}
