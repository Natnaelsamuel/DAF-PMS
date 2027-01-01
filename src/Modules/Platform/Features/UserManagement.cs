using System.ComponentModel.DataAnnotations;

namespace DafPms.Modules.Platform.Features;

internal sealed record CompanyUserView(
    Guid MembershipId,
    string Email,
    bool EmailConfirmed,
    bool Disabled,
    bool MustChangePassword);

internal sealed record StaffUserView(
    Guid AccountId,
    string Email,
    bool EmailConfirmed,
    bool Disabled,
    bool MustChangePassword,
    bool IsBootstrapAdministrator);

internal sealed record ProvisionUserRequest(string Email, string? TemporaryPassword);
internal sealed record CompanyUserResult(PlatformError Error = PlatformError.None, CompanyUserView? User = null);
internal sealed record StaffUserResult(PlatformError Error = PlatformError.None, StaffUserView? User = null);

internal interface IUserStore
{
    Task<CompanyUserView[]> ListCompanyAsync(int page, CancellationToken ct);
    Task<CompanyUserResult> ProvisionCompanyAsync(string email, string? temporaryPassword, CancellationToken ct);
    Task<PlatformError> SetCompanyUserDisabledAsync(Guid membershipId, bool disable, CancellationToken ct);

    Task<StaffUserView[]> ListStaffAsync(int page, CancellationToken ct);
    Task<StaffUserResult> ProvisionStaffAsync(string email, string temporaryPassword, CancellationToken ct);
    Task<PlatformError> SetStaffUserDisabledAsync(Guid accountId, bool disable, CancellationToken ct);
}

internal sealed class UserManagement(IUserStore store)
{
    public Task<CompanyUserView[]> ListCompanyAsync(int page, CancellationToken ct) =>
        store.ListCompanyAsync(page, ct);

    public Task<CompanyUserResult> ProvisionCompanyAsync(string? email, string? temporaryPassword, CancellationToken ct)
    {
        if (!ValidEmail(email) || (temporaryPassword is not null && !ValidPassword(temporaryPassword)))
        {
            return Task.FromResult(new CompanyUserResult(PlatformError.Invalid));
        }

        return store.ProvisionCompanyAsync(email!.Trim(), temporaryPassword, ct);
    }

    public Task<PlatformError> SetCompanyUserDisabledAsync(Guid membershipId, bool disable, CancellationToken ct) =>
        store.SetCompanyUserDisabledAsync(membershipId, disable, ct);

    public Task<StaffUserView[]> ListStaffAsync(int page, CancellationToken ct) =>
        store.ListStaffAsync(page, ct);

    public Task<StaffUserResult> ProvisionStaffAsync(string? email, string? temporaryPassword, CancellationToken ct)
    {
        if (!ValidEmail(email) || !ValidPassword(temporaryPassword))
        {
            return Task.FromResult(new StaffUserResult(PlatformError.Invalid));
        }

        return store.ProvisionStaffAsync(email!.Trim(), temporaryPassword!, ct);
    }

    public Task<PlatformError> SetStaffUserDisabledAsync(Guid accountId, bool disable, CancellationToken ct) =>
        store.SetStaffUserDisabledAsync(accountId, disable, ct);

    private static bool ValidEmail(string? email) =>
        email is { Length: > 0 and <= 256 } && new EmailAddressAttribute().IsValid(email.Trim());

    private static bool ValidPassword(string? password) =>
        password is { Length: >= 12 and <= 256 };
}
