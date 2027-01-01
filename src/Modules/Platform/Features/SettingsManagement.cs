using DafPms.Modules.Platform.Domain;

namespace DafPms.Modules.Platform.Features;

internal sealed record OrganizationSettingsView(
    string DisplayName,
    string DefaultCurrency,
    string DefaultLanguage,
    string TimeZone,
    DateTimeOffset? UpdatedAt,
    byte[] Version, string? LegalName = null, byte[]? OrganizationVersion = null)
{
    public static OrganizationSettingsView Default => new(
        "",
        OrganizationSettings.DefaultCurrencyCode,
        OrganizationSettings.DefaultLanguageCode,
        OrganizationSettings.DefaultTimeZoneId,
        null,
        []);

    public static OrganizationSettingsView From(OrganizationSettings settings) => new(
        settings.DisplayName,
        settings.DefaultCurrency,
        settings.DefaultLanguage,
        settings.TimeZone,
        settings.UpdatedAt,
        settings.Version);
}

internal sealed record OrganizationSettingsUpdate(
    string DisplayName,
    string DefaultCurrency,
    string DefaultLanguage,
    string TimeZone,
    byte[]? Version, byte[]? OrganizationVersion = null);

internal sealed record SettingsResult(PlatformError Error = PlatformError.None, OrganizationSettingsView? Settings = null);

internal interface ISettingsStore
{
    Task<OrganizationSettingsView> GetAsync(CancellationToken ct);
    Task<SettingsResult> UpdateAsync(string displayName, string currency, string language,
        string timeZone, byte[]? version, byte[]? organizationVersion, CancellationToken ct);
}

internal sealed class SettingsManagement(ISettingsStore store)
{
    public Task<OrganizationSettingsView> GetAsync(CancellationToken ct) => store.GetAsync(ct);

    public Task<SettingsResult> UpdateAsync(OrganizationSettingsUpdate? request, CancellationToken ct)
    {
        if (request is null)
        {
            return Task.FromResult(new SettingsResult(PlatformError.Invalid));
        }

        var name = request.DisplayName?.Trim() ?? "";
        var currency = (request.DefaultCurrency?.Trim() ?? "").ToUpperInvariant();
        var language = (request.DefaultLanguage?.Trim() ?? "").ToLowerInvariant();
        var zone = request.TimeZone?.Trim() ?? "";
        if (name.Length is 0 or > 200 || name.Any(char.IsControl) || !OrganizationSettings.IsValidCurrency(currency) ||
            !OrganizationSettings.IsValidLanguage(language) || !OrganizationSettings.IsValidTimeZone(zone) ||
            request.Version is { Length: not (0 or 8) } || request.OrganizationVersion is { Length: not 8 })
        {
            return Task.FromResult(new SettingsResult(PlatformError.Invalid));
        }

        return store.UpdateAsync(name, currency, language, zone, request.Version, request.OrganizationVersion, ct);
    }
}
