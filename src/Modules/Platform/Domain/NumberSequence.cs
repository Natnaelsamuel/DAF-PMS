using DafPms.Shared;

namespace DafPms.Modules.Platform.Domain;

internal sealed class NumberSequence : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }
    public string Scope { get; private set; } = "";
    public long CurrentValue { get; private set; }

    public static string NormalizeScope(string scope)
    {
        var trimmed = scope?.Trim().ToLowerInvariant() ?? "";
        if (trimmed.Length is 0 or > 64 || !trimmed.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '-' or '_'))
        {
            throw new ArgumentException("Numbering scope must be 1-64 lowercase ASCII letters, digits, '.', '-' or '_'.", nameof(scope));
        }

        return trimmed;
    }

    public static string ValidateFormat(string prefix, int digits)
    {
        var cleanPrefix = prefix?.Trim().ToUpperInvariant() ?? "";
        if (cleanPrefix.Length is 0 or > 16)
        {
            throw new ArgumentException("Prefix must be 1-16 characters.", nameof(prefix));
        }

        if (digits is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), "Digits must be between 1 and 12.");
        }

        return cleanPrefix;
    }

    public static string Format(string prefix, long number, int digits) =>
        $"{ValidateFormat(prefix, digits)}-{number.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits, '0')}";
}
