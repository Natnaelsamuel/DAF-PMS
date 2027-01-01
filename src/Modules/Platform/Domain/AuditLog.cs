using System.Text.Json;
using DafPms.Shared;

namespace DafPms.Modules.Platform.Domain;

internal abstract class AuditRecord
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public Guid? ActorUserId { get; protected set; }
    public string Action { get; protected set; } = "";
    public string EntityType { get; protected set; } = "";
    public string EntityId { get; protected set; } = "";
    public string ChangesJson { get; protected set; } = "{}";
    public DateTimeOffset OccurredAt { get; protected set; }
}

internal sealed class StaffAuditLog : AuditRecord
{
    public static StaffAuditLog Record(Guid? actorUserId, string action, string entityType,
        string entityId, IReadOnlyDictionary<string, object?>? changes, DateTimeOffset occurredAt) => new()
    {
        ActorUserId = actorUserId,
        Action = AuditSanitizer.CleanText(action, 100),
        EntityType = AuditSanitizer.CleanText(entityType, 100),
        EntityId = AuditSanitizer.CleanText(entityId, 128),
        ChangesJson = AuditSanitizer.Serialize(changes),
        OccurredAt = occurredAt
    };
}

internal sealed class CompanyAuditLog : AuditRecord, IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public static CompanyAuditLog Record(Guid? actorUserId, string action, string entityType,
        string entityId, IReadOnlyDictionary<string, object?>? changes, DateTimeOffset occurredAt) => new()
    {
        ActorUserId = actorUserId,
        Action = AuditSanitizer.CleanText(action, 100),
        EntityType = AuditSanitizer.CleanText(entityType, 100),
        EntityId = AuditSanitizer.CleanText(entityId, 128),
        ChangesJson = AuditSanitizer.Serialize(changes),
        OccurredAt = occurredAt
    };
}

internal static class AuditSanitizer
{
    private static readonly string[] SecretMarkers =
    [
        "password", "secret", "token", "authorization", "cookie",
        "apikey", "hash", "salt", "credential", "signature", "privatekey",
        "email", "phone", "passcode", "verificationcode", "resetcode", "connectionstring", "querystring"
    ];

    public static string CleanText(string? value, int maxLength)
    {
        var text = StripQueryString(value?.Trim() ?? "");
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    public static string Serialize(IReadOnlyDictionary<string, object?>? changes)
    {
        if (changes is null || changes.Count == 0)
        {
            return "{}";
        }

        var clean = SanitizeDictionary(changes, depth: 0);
        return JsonSerializer.Serialize(clean);
    }

    private static Dictionary<string, object?> SanitizeDictionary(
        IReadOnlyDictionary<string, object?> source, int depth)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in source)
        {
            var safeKey = CleanText(key, 64);
            if (safeKey.Length == 0)
            {
                continue;
            }

            result[safeKey] = IsSensitiveKey(key) ? "[redacted]" : SanitizeValue(value, depth + 1);
        }

        return result;
    }

    private static object? SanitizeValue(object? value, int depth)
    {
        if (value is null)
        {
            return null;
        }

        if (value is byte[] or ReadOnlyMemory<byte> or Memory<byte> or Stream)
        {
            return "[omitted:bytes]";
        }

        if (value is string text)
        {
            return CleanText(text, 500);
        }

        if (value is bool or int or long or decimal or double or float or Guid or DateTimeOffset or DateOnly)
        {
            return value;
        }

        if (depth >= 4)
        {
            return "[omitted:depth]";
        }

        if (value is IReadOnlyDictionary<string, object?> dict)
        {
            return SanitizeDictionary(dict, depth);
        }

        if (value is IDictionary<string, object?> mutableDict)
        {
            return SanitizeDictionary(new Dictionary<string, object?>(mutableDict), depth);
        }

        if (value is IEnumerable<string> strings)
        {
            return strings.Take(50).Select(item => CleanText(item, 200)).ToArray();
        }

        // A record or an anonymous object's ToString can include all of its private data.
        return "[omitted:object]";
    }

    private static bool IsSensitiveKey(string key)
    {
        var lower = new string(key.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return lower is "tin" or "taxid" or "code" or "otp" or "pin" or "address" or "fullname" or "taxidentifier"
            || SecretMarkers.Any(marker => lower.Contains(marker, StringComparison.Ordinal));
    }

    public static string StripQueryString(string value)
    {
        var queryIndex = value.IndexOf('?');
        return queryIndex >= 0 ? value[..queryIndex] : value;
    }
}
