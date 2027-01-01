using DafPms.Shared;

namespace DafPms.Modules.Platform.Domain;

internal sealed class OutboxMessage : IOrganizationOwned
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string EventType { get; private set; } = "";
    public string PayloadJson { get; private set; } = "{}";
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
    public byte[] Version { get; private set; } = null!;

    public static OutboxMessage Create(string eventType, string payloadJson, DateTimeOffset occurredAt)
    {
        var cleanType = eventType?.Trim() ?? "";
        if (cleanType.Length is 0 or > 128)
        {
            throw new ArgumentException("EventType must be between 1 and 128 characters.", nameof(eventType));
        }

        return new OutboxMessage
        {
            EventType = cleanType,
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
            OccurredAt = occurredAt
        };
    }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        LastError = null;
    }

    public void RecordFailure()
    {
        Attempts++;
        LastError = "dispatch_failed";
    }
}
