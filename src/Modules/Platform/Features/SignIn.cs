using System.ComponentModel.DataAnnotations;
using System.Diagnostics;

namespace DafPms.Modules.Platform.Features;

internal sealed class SignInSettings
{
    [Range(1, 15)] public int AccessMinutes { get; init; } = 10;
    [Range(1, 30)] public int RefreshDays { get; init; } = 7;
    [Range(1, 30)] public int CodeMinutes { get; init; } = 15;
    [Range(1, 10)] public int CodeAttempts { get; init; } = 5;
    [Range(1, 10)] public int LoginAttempts { get; init; } = 5;
    [Range(1, 60)] public int LockoutMinutes { get; init; } = 15;
    [Range(1, 100)] public int RequestsPerMinute { get; init; } = 20;
}

internal sealed class Credentials(string accessToken, string refreshToken, DateTimeOffset accessUntil,
    DateTimeOffset refreshUntil, bool mustChangePassword)
{
    public string AccessToken => accessToken;
    public string RefreshToken => refreshToken;
    public DateTimeOffset AccessUntil => accessUntil;
    public DateTimeOffset RefreshUntil => refreshUntil;
    public bool MustChangePassword => mustChangePassword;
    internal Guid SessionId { get; init; }
}

internal sealed record Principal(Guid AccountId, Guid SessionId, Guid? OrganizationId, Guid? GrantId,
    bool MustChangePassword, bool PlatformAdministrator, bool PlatformStaff)
{
    public string[] Granted { get; init; } = [];
}

internal interface ICodeDelivery
{
    bool Available { get; }
    Task DeliverAsync(string email, string code, bool verification, CancellationToken ct);
}

internal interface IAccounts
{
    Task StartRegistrationAsync(string email, CancellationToken ct);
    Task<bool> CompleteRegistrationAsync(string email, string code, string password, CancellationToken ct);
    Task<bool> BootstrapAsync(string email, string password, CancellationToken ct);
    Task RequestAsync(string email, bool verification, CancellationToken ct);
    Task<bool> ConfirmAsync(string email, string code, string? newPassword, CancellationToken ct);
    Task<Credentials?> LoginAsync(string email, string password, Guid? grant, CancellationToken ct);
    Task<bool> ChangeAsync(Guid user, Guid session, string current, string replacement, CancellationToken ct);
}

internal sealed record CompanyChoice(Guid MembershipId, string Name);
internal sealed record SessionView(string Email, bool PlatformStaff, string[] Permissions,
    CompanyChoice? ActiveCompany, CompanyChoice[] Companies, bool HasMore);

internal interface ISessions
{
    Task<SessionView?> DescribeAsync(Guid user, Guid session, string[] permissions, int page, CancellationToken ct);
    Task<Principal?> AuthenticateAsync(string access, CancellationToken ct);
    Task<Credentials?> RefreshAsync(string refresh, CancellationToken ct);
    Task LogoutAsync(Guid user, Guid session, CancellationToken ct);
    Task<Guid[]> MembershipsAsync(Guid user, int page, CancellationToken ct);
}

internal sealed class SignIn(IAccounts accounts, ISessions sessions)
{
    public async Task<bool> BootstrapAsync(string? email, string? password, CancellationToken ct) =>
        ValidEmail(email) && ValidPassword(password)
        && await accounts.BootstrapAsync(email!.Trim(), password!, ct);

    public async Task<Credentials?> LoginAsync(string? email, string? password, Guid? membershipId,
        CancellationToken ct) =>
        ValidEmail(email) && ValidPassword(password)
            ? await accounts.LoginAsync(email!.Trim(), password!, membershipId, ct) : null;

    public async Task RequestAsync(string? email, bool verification, CancellationToken ct, bool registration = false)
    {
        // Mask normal differences in lookup, database write and local pickup time.
        var start = Stopwatch.GetTimestamp();
        if (ValidEmail(email))
        {
            if (registration)
            {
                await accounts.StartRegistrationAsync(email!.Trim(), ct);
            }
            else
            {
                await accounts.RequestAsync(email!.Trim(), verification, ct);
            }
        }
        var remaining = TimeSpan.FromMilliseconds(150) - Stopwatch.GetElapsedTime(start);
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining, ct);
        }
    }

    public async Task<bool> CompleteRegistrationAsync(string? email, string? code, string? password, CancellationToken ct) =>
        ValidEmail(email) && ValidCode(code) && ValidPassword(password)
        && await accounts.CompleteRegistrationAsync(email!.Trim(), code!, password!, ct);

    public async Task<bool> VerifyAsync(string? email, string? code, CancellationToken ct) =>
        ValidEmail(email) && ValidCode(code)
        && await accounts.ConfirmAsync(email!.Trim(), code!, null, ct);

    public async Task<bool> RecoverAsync(string? email, string? code, string? password, CancellationToken ct) =>
        ValidEmail(email) && ValidCode(code) && ValidPassword(password)
        && await accounts.ConfirmAsync(email!.Trim(), code!, password!, ct);

    public async Task<bool> ChangeAsync(Guid user, Guid session, string? current, string? next, CancellationToken ct) =>
        ValidPassword(current) && ValidPassword(next) && current != next
        && await accounts.ChangeAsync(user, session, current!, next!, ct);

    public Task<Credentials?> RefreshAsync(string? token, CancellationToken ct) =>
        token is { Length: 64 } ? sessions.RefreshAsync(token, ct) : Task.FromResult<Credentials?>(null);

    private static bool ValidEmail(string? email) => email is { Length: > 0 and <= 256 }
        && new EmailAddressAttribute().IsValid(email.Trim());

    private static bool ValidCode(string? code) => code is { Length: > 0 and <= 128 };
    private static bool ValidPassword(string? password) => password is { Length: > 0 and <= 256 };
}
