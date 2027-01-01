using Microsoft.AspNetCore.Identity;

namespace DafPms.Modules.Platform.Data;

internal sealed class Account : IdentityUser<Guid>
{
    public bool IsBootstrapAdministrator { get; private set; }
    public bool IsPlatformStaff { get; private set; }
    public bool MustChangePassword { get; private set; }
    public bool Disabled { get; private set; }
    public byte[] Version { get; private set; } = null!;

    public static Account Register(string email, bool bootstrap = false, bool platformStaff = false) => new()
    {
        Id = Guid.NewGuid(),
        UserName = email,
        Email = email,
        IsBootstrapAdministrator = bootstrap,
        IsPlatformStaff = bootstrap || platformStaff,
        MustChangePassword = bootstrap
    };

    public void Disable()
    {
        Disabled = true;
        RevokeSessions();
    }

    public void Reactivate() => Disabled = false;

    public static Account Provision(string email, bool platformStaff = false) => new()
    {
        Id = Guid.NewGuid(),
        UserName = email,
        Email = email,
        IsBootstrapAdministrator = false,
        IsPlatformStaff = platformStaff,
        MustChangePassword = true
    };

    // Role assignment changes must invalidate every active organization session.
    public void RolesChanged() => RevokeSessions();

    public void PasswordReplaced()
    {
        MustChangePassword = false;
        AccessFailedCount = 0;
        LockoutEnd = null;
    }

    private void RevokeSessions() => SecurityStamp = Guid.NewGuid().ToString("N");
}

// Account-owned directory of sign-in choices. No company records or role permissions live here.
internal sealed class LoginGrant(Guid accountId, Guid organizationId)
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid AccountId { get; private set; } = accountId;
    public Guid OrganizationId { get; private set; } = organizationId;
    public byte[] Version { get; private set; } = null!;
    public bool Disabled { get; private set; }

    public void Disable() => Disabled = true;
    public void Reactivate() => Disabled = false;
}
