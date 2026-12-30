namespace DafPms.Modules.Platform.Domain;

internal sealed class Session
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid AccountId { get; private set; }
    public Guid? GrantId { get; private set; }
    public string SecurityStamp { get; private set; } = null!;
    public string AccessHash { get; private set; } = null!;
    public string RefreshHash { get; private set; } = null!;
    public DateTimeOffset AccessUntil { get; private set; }
    public DateTimeOffset RefreshUntil { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public byte[] Version { get; private set; } = null!;

    private Session() { }

    public Session(Guid accountId, Guid? grantId, string stamp, DateTimeOffset refreshUntil)
    {
        AccountId = accountId;
        GrantId = grantId;
        SecurityStamp = stamp;
        RefreshUntil = refreshUntil;
    }

    public bool Active(string? stamp, DateTimeOffset now) =>
        RevokedAt is null && now < RefreshUntil && SecurityStamp == stamp;

    public void Rotate(string accessHash, string refreshHash, DateTimeOffset accessUntil)
    {
        AccessHash = accessHash;
        RefreshHash = refreshHash;
        AccessUntil = accessUntil < RefreshUntil ? accessUntil : RefreshUntil;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}

internal sealed class SpentRefresh(string hash, Guid sessionId)
{
    public string Hash { get; private set; } = hash;
    public Guid SessionId { get; private set; } = sessionId;
}
