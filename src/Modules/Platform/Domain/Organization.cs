namespace DafPms.Modules.Platform.Domain;

internal enum OrganizationStatus
{
    Active = 1,
    Deactivated = 2
}

internal sealed partial class Organization
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = "";
    public string NormalizedName { get; private set; } = "";
    public string Tin { get; private set; } = "";
    public string NormalizedTin { get; private set; } = "";
    public OrganizationStatus Status { get; private set; } = OrganizationStatus.Active;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public byte[] Version { get; private set; } = null!;

    public static Organization Create(string name, string tin, DateTimeOffset now)
    {
        var org = new Organization { CreatedAt = now, Status = OrganizationStatus.Active };
        org.Update(name, tin, now);
        return org;
    }

    public void Update(string name, string tin, DateTimeOffset now)
    {
        var cleanName = NormalizeRequired(name, 200, nameof(name));
        var cleanTin = NormalizeRequired(tin, 64, nameof(tin));
        Name = cleanName;
        NormalizedName = cleanName.ToUpperInvariant();
        Tin = cleanTin;
        NormalizedTin = cleanTin.ToUpperInvariant();
        UpdatedAt = now;
    }

    public bool Deactivate(DateTimeOffset now)
    {
        if (Status == OrganizationStatus.Deactivated)
        {
            return false;
        }

        Status = OrganizationStatus.Deactivated;
        UpdatedAt = now;
        return true;
    }

    public bool Reactivate(DateTimeOffset now)
    {
        if (Status == OrganizationStatus.Active)
        {
            return false;
        }

        Status = OrganizationStatus.Active;
        UpdatedAt = now;
        return true;
    }

    private static string NormalizeRequired(string value, int maxLength, string paramName)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length == 0 || trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Value must be between 1 and {maxLength} characters.", paramName);
        }

        return trimmed;
    }
}
