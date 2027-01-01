using System.Security.Cryptography;

namespace DafPms.Modules.Platform.Domain;

internal enum Purpose { Verify, Recover, Register }

internal sealed class EmailChallenge
{
    public Guid AccountId { get; private set; }
    public Purpose Purpose { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int Remaining { get; private set; }
    public byte[] Digest { get; private set; } = null!;
    public string SecurityStamp { get; private set; } = null!;
    public byte[] Version { get; private set; } = null!;

    private EmailChallenge() { }

    public EmailChallenge(Guid accountId) => AccountId = accountId;

    public void Issue(Purpose purpose, string stamp, byte[] digest, DateTimeOffset expiresAt, int attempts)
    {
        Purpose = purpose;
        SecurityStamp = stamp;
        Digest = digest;
        ExpiresAt = expiresAt;
        Remaining = attempts;
    }

    public bool Consume(Purpose purpose, string? stamp, byte[] digest, DateTimeOffset now)
    {
        if (Purpose != purpose || SecurityStamp != stamp || now >= ExpiresAt || Remaining <= 0)
        {
            return false;
        }

        Remaining--;
        if (!CryptographicOperations.FixedTimeEquals(Digest, digest))
        {
            return false;
        }

        Remaining = 0;
        return true;
    }
}
