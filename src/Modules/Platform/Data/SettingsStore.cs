using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed class SettingsStore(CompanyDatabases companies, ICurrentContext current, TimeProvider clock)
    : ISettingsStore
{
    public async Task<OrganizationSettingsView> GetAsync(CancellationToken ct)
    {
        await using var company = companies.Open(current);
        var row = await company.Set<OrganizationSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        return row is null ? OrganizationSettingsView.Default : OrganizationSettingsView.From(row);
    }

    public async Task<SettingsResult> UpdateAsync(string displayName, string currency, string language,
        string timeZone, byte[]? version, CancellationToken ct)
    {
        await using var company = companies.Open(current);
        var row = await company.Set<OrganizationSettings>().SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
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
            new Dictionary<string, object?>
            {
                ["displayName"] = row.DisplayName,
                ["defaultCurrency"] = row.DefaultCurrency,
                ["defaultLanguage"] = row.DefaultLanguage,
                ["timeZone"] = row.TimeZone
            }, now));

        try
        {
            await company.SaveChangesAsync(ct);
            return new(Settings: OrganizationSettingsView.From(row));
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
