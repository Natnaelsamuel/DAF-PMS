using DafPms.Shared;

namespace DafPms.Modules.Platform.Domain;

internal sealed class OrganizationSettings : IOrganizationOwned
{
    public const string DefaultCurrencyCode = "ETB";
    public const string DefaultLanguageCode = "en";
    public const string DefaultTimeZoneId = "Africa/Addis_Ababa";

    public Guid OrganizationId { get; set; }
    public string DisplayName { get; private set; } = "";
    public string DefaultCurrency { get; private set; } = DefaultCurrencyCode;
    public string DefaultLanguage { get; private set; } = DefaultLanguageCode;
    public string TimeZone { get; private set; } = DefaultTimeZoneId;
    public DateTimeOffset UpdatedAt { get; private set; }
    public byte[] Version { get; private set; } = null!;

    public static bool IsValidCurrency(string? currency) =>
        currency is { Length: 3 } && currency.All(char.IsAsciiLetterUpper);

    public static bool IsValidLanguage(string? language) => language is "en" or "am";

    public static bool IsValidTimeZone(string zone) =>
        zone.Length is > 0 and <= 64 && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _);

    public void Apply(string displayName, string currency, string language, string timeZone, DateTimeOffset now)
    {
        var cleanName = displayName?.Trim() ?? "";
        if (cleanName.Length is 0 or > 200)
        {
            throw new ArgumentException("DisplayName must be between 1 and 200 characters.", nameof(displayName));
        }

        var cleanCurrency = (currency?.Trim() ?? "").ToUpperInvariant();
        if (!IsValidCurrency(cleanCurrency))
        {
            throw new ArgumentException("DefaultCurrency must be a 3-letter ISO code.", nameof(currency));
        }

        var cleanLanguage = (language?.Trim() ?? "").ToLowerInvariant();
        if (!IsValidLanguage(cleanLanguage))
        {
            throw new ArgumentException("DefaultLanguage must be 'en' or 'am'.", nameof(language));
        }

        var cleanZone = timeZone?.Trim() ?? "";
        if (!IsValidTimeZone(cleanZone))
        {
            throw new ArgumentException("TimeZone must identify a supported time zone.", nameof(timeZone));
        }

        DisplayName = cleanName;
        DefaultCurrency = cleanCurrency;
        DefaultLanguage = cleanLanguage;
        TimeZone = cleanZone;
        UpdatedAt = now;
    }
}
