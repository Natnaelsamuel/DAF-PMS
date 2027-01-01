using DafPms.Modules.Platform.Domain;
using DafPms.Shared;

namespace DafPms.Modules.Platform.Features;

internal sealed record FormRules(string Representative, string Phone, string Address, string License, string Website,
    byte[] Version, RegistrationField[]? CustomFields = null)
{
    public static FormRules From(RegistrationForm form, RegistrationField[] fields) =>
        new(form.Representative, form.Phone, form.Address, form.License, form.Website, form.Version, fields);

    public bool Valid() => new[] { Representative, Phone, Address, License, Website }
        .All(mode => mode is "required" or "optional" or "hidden") && RegistrationField.ValidSet(CustomFields ?? []);

    public bool Accepts(ApplicationInput input) =>
        Field(input.Name, "required", 200) && Field(input.Tin, "required", 64) &&
        Field(input.Representative, Representative, 120) && Field(input.Address, Address, 300) &&
        Field(input.License, License, 100) && Field(input.Phone, Phone, 30) && Field(input.Website, Website, 250) &&
        (input.Phone is null || (input.Phone.Count(char.IsAsciiDigit) is >= 7 and <= 15 &&
            input.Phone.All(c => char.IsAsciiDigit(c) || "+- ()".Contains(c)))) &&
        (input.Website is null || (Uri.TryCreate(input.Website, UriKind.Absolute, out var uri)
            && uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0));

    private static bool Field(string? value, string mode, int limit) =>
        value is null ? mode != "required" : mode != "hidden" && value.Length > 0 &&
        value.Length <= limit && !value.Any(char.IsControl);
}

internal sealed record ApplicationInput(string Name, string Tin, string? Representative = null, string? Phone = null,
    string? Address = null, string? License = null, string? Website = null,
    Dictionary<Guid, string?>? Answers = null, byte[]? FormVersion = null)
{
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public ApplicationInput Trimmed() => new(Name?.Trim() ?? "", Tin?.Trim() ?? "", Clean(Representative),
        Clean(Phone), Clean(Address), Clean(License), Clean(Website), Answers, FormVersion);
}

internal sealed record ApplicationView(Guid Id, string Name, string Tin, string Email, string? Representative,
    string? Phone, string? Address, string? License, string? Website, string State, DateTimeOffset VerifiedAtSubmission,
    DateTimeOffset? DecidedAt, string? Reason, byte[] Version, string? Subscription, string? Plan, DateOnly? RenewalDate,
    RegistrationAnswer[] Answers);

internal sealed record Decision(byte[] Version, Guid? PlanId = null, string? Reason = null);
internal sealed record PlanInput(string Name, decimal? Price, int TermDays, int MaxUsers);
internal sealed record PlanAvailability(bool Available, byte[] Version);
internal sealed record PlanView(Guid Id, string Name, decimal Price, string Currency, int TermDays, int MaxUsers,
    bool Available, byte[] Version);
internal sealed record SubscriptionView(Guid Id, string Name, string Status, Guid? PlanId, string? Plan,
    DateOnly? RenewalDate, int ActiveUsers, int? MaxUsers, byte[] Version, bool ManuallySuspended);
internal sealed record SubscriptionChange(string Action, string Reason, byte[] Version, Guid? PlanId = null,
    DateOnly? RenewalDate = null);

internal enum OnboardingError { None, Invalid, Missing, Forbidden, Conflict, Capacity, Unverified }

internal interface IOnboardingStore
{
    Task<FormRules> FormAsync(CancellationToken ct);
    Task<OnboardingError> ConfigureAsync(FormRules input, CancellationToken ct);
    Task<OnboardingError> SubmitAsync(ApplicationInput input, CancellationToken ct);
    Task<ApplicationView[]> ApplicationsAsync(Guid? submitter, int page, CancellationToken ct);
    Task<OnboardingError> DecideAsync(Guid id, Decision input, CancellationToken ct);
    Task<PlanView[]> PlansAsync(int page, bool availableOnly, CancellationToken ct);
    Task<OnboardingError> PublishAsync(PlanInput input, CancellationToken ct);
    Task<OnboardingError> AvailabilityAsync(Guid id, PlanAvailability input, CancellationToken ct);
    Task<SubscriptionView[]> SubscriptionsAsync(int page, CancellationToken ct);
    Task<OnboardingError> ChangeAsync(Guid id, SubscriptionChange input, CancellationToken ct);
}

internal sealed class Onboarding(IOnboardingStore store, ICurrentContext current)
{
    private static Task<OnboardingError> Invalid() => Task.FromResult(OnboardingError.Invalid);
    public Task<FormRules> FormAsync(CancellationToken ct) => store.FormAsync(ct);
    public Task<OnboardingError> ConfigureAsync(FormRules input, CancellationToken ct) =>
        input.Valid() && input.Version is { Length: 0 or 8 } ? store.ConfigureAsync(input, ct) : Invalid();

    public Task<OnboardingError> SubmitAsync(ApplicationInput input, CancellationToken ct) =>
        store.SubmitAsync(input.Trimmed(), ct);

    public Task<ApplicationView[]> MineAsync(int page, CancellationToken ct) =>
        store.ApplicationsAsync(current.UserId ?? throw new InvalidOperationException(), page, ct);
    public Task<ApplicationView[]> ReviewAsync(int page, CancellationToken ct) =>
        store.ApplicationsAsync(null, page, ct);

    public Task<OnboardingError> ApproveAsync(Guid id, Decision input, CancellationToken ct) =>
        input.Version is { Length: 8 } && input.PlanId is { } plan && plan != Guid.Empty && input.Reason is null
            ? store.DecideAsync(id, input, ct) : Invalid();

    public Task<OnboardingError> RejectAsync(Guid id, Decision input, CancellationToken ct) =>
        input.Version is { Length: 8 } && input.PlanId is null && input.Reason?.Trim() is { Length: > 0 and <= 500 }
            && !input.Reason.Any(char.IsControl) ? store.DecideAsync(id, input with { Reason = input.Reason.Trim() }, ct)
            : Invalid();

    public Task<PlanView[]> PlansAsync(int page, bool availableOnly, CancellationToken ct) =>
        store.PlansAsync(page, availableOnly, ct);

    public Task<OnboardingError> PublishAsync(PlanInput input, CancellationToken ct) =>
        input.Name?.Trim() is { Length: > 0 and <= 100 } && !input.Name.Any(char.IsControl)
        && input.Price is >= 0 and < 10000000000000000m && decimal.Round(input.Price.Value, 2) == input.Price
        && input.TermDays is >= 1 and <= 3650 && input.MaxUsers > 0
            ? store.PublishAsync(input with { Name = input.Name.Trim() }, ct) : Invalid();

    public Task<OnboardingError> AvailabilityAsync(Guid id, PlanAvailability input, CancellationToken ct) =>
        input.Version is { Length: 8 } ? store.AvailabilityAsync(id, input, ct) : Invalid();

    public Task<SubscriptionView[]> SubscriptionsAsync(int page, CancellationToken ct) =>
        store.SubscriptionsAsync(page, ct);

    public Task<OnboardingError> ChangeAsync(Guid id, SubscriptionChange input, CancellationToken ct)
    {
        if (input.Version is not { Length: 8 } || input.Reason is not
            ("initial" or "renewal" or "correction" or "request" or "policy" or "upgrade")) return Invalid();
        var valid = input.Action switch
        {
            "assign" => input.PlanId.HasValue && !input.RenewalDate.HasValue,
            "renew" => !input.PlanId.HasValue && input.RenewalDate is { Year: >= 2000 and <= 9998 },
            "suspend" or "restore" => !input.PlanId.HasValue && !input.RenewalDate.HasValue,
            _ => false
        };
        return valid ? store.ChangeAsync(id, input, ct) : Invalid();
    }
}
