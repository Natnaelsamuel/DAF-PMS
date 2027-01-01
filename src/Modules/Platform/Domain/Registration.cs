namespace DafPms.Modules.Platform.Domain;

internal enum RegistrationState { Pending, Approved, Rejected }

internal sealed class Registration
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid SubmitterId { get; private set; }
    public DateTimeOffset VerifiedAtSubmission { get; private set; }
    public string Name { get; private set; } = "";
    public string Tin { get; private set; } = "";
    public string NormalizedTin { get; private set; } = "";
    public string? Representative { get; private set; }
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public string? License { get; private set; }
    public string? AnswersJson { get; private set; }
    public string? Website { get; private set; }
    public RegistrationState State { get; private set; }
    public Guid? ReviewerId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? Reason { get; private set; }
    public Guid? ApprovedOrganizationId { get; private set; }
    public byte[] Version { get; private set; } = null!;

    // Applications can only be submitted from an already verified account.
    public static Registration Submit(Guid user, string name, string tin, string? representative, string? phone,
        string? address, string? license, string? website, DateTimeOffset now, string? answersJson = null) => new()
    {
        SubmitterId = user, VerifiedAtSubmission = now, Name = name, Tin = tin,
        NormalizedTin = tin.ToUpperInvariant(), Representative = representative, Phone = phone,
        Address = address, License = license, Website = website, AnswersJson = answersJson
    };

    public void Approve(Guid reviewer, Organization organization, DateTimeOffset now)
    {
        Decide(reviewer, RegistrationState.Approved, now);
        ApprovedOrganizationId = organization.Id;
    }

    public void Reject(Guid reviewer, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Decide(reviewer, RegistrationState.Rejected, now);
        Reason = reason;
    }

    private void Decide(Guid reviewer, RegistrationState outcome, DateTimeOffset now)
    {
        if (State != RegistrationState.Pending || reviewer == SubmitterId)
        {
            throw new InvalidOperationException("Invalid registration decision.");
        }
        ReviewerId = reviewer;
        DecidedAt = now;
        State = outcome;
    }
}

internal sealed class RegistrationForm
{
    public int Id { get; private set; } = 1;
    public string Representative { get; private set; } = "required";
    public string Phone { get; private set; } = "required";
    public string Address { get; private set; } = "required";
    public string License { get; private set; } = "optional";
    public string? CustomFieldsJson { get; private set; }
    public string Website { get; private set; } = "hidden";
    public byte[] Version { get; private set; } = [];

    public void Configure(string representative, string phone, string address, string license, string website,
        string? customFieldsJson)
    {
        Representative = representative;
        Phone = phone;
        Address = address;
        License = license;
        Website = website;
        CustomFieldsJson = customFieldsJson;
    }
}
