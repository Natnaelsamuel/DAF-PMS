using System.Collections.Frozen;

namespace DafPms.Modules.Platform.Features;

internal enum RoleArea { Company, Staff }

internal static class Permissions
{
    public const string ChangePassword = "platform.password.change";
    public const string Logout = "platform.session.end";
    public const string Memberships = "platform.membership.list";
    public const string ReadSession = "platform.session.read";
    public const string Health = "platform.health.read";
    public const string ReadRoles = "platform.roles.read";
    public const string ManageRoles = "platform.roles.manage";
    public const string AssignRoles = "platform.roles.assign";
    public const string ReadUsers = "platform.users.read";
    public const string ManageUsers = "platform.users.manage";
    public const string ReadSettings = "platform.settings.read";
    public const string ManageSettings = "platform.settings.manage";
    public const string ReadAudit = "platform.audit.read";
    public const string ReadStaffRoles = "platform.staffroles.read";
    public const string ManageStaffRoles = "platform.staffroles.manage";
    public const string AssignStaffRoles = "platform.staffroles.assign";
    public const string ReadOrganizations = "platform.organizations.read";
    public const string ManageOrganizations = "platform.organizations.manage";
    public const string ReadStaffUsers = "platform.staffusers.read";
    public const string ManageStaffUsers = "platform.staffusers.manage";
    public const string ReadStaffAudit = "platform.staffaudit.read";
    public const string SubmitRegistration = "platform.registrations.submit";
    public const string ReviewRegistrations = "platform.registrations.review";
    public const string ConfigureRegistration = "platform.registrationform.manage";
    public const string ManagePlans = "platform.plans.manage";
    public const string ManageSubscriptions = "platform.subscriptions.manage";

    public static readonly FrozenSet<string> Company =
        new[]
        {
            ReadRoles, ManageRoles, AssignRoles,
            ReadUsers, ManageUsers,
            ReadSettings, ManageSettings,
            ReadAudit
        }.ToFrozenSet(StringComparer.Ordinal);
    public static readonly FrozenSet<string> Staff =
        new[]
        {
            Health,
            ReadStaffRoles, ManageStaffRoles, AssignStaffRoles,
            ReadOrganizations, ManageOrganizations,
            ReadStaffUsers, ManageStaffUsers,
            ReadStaffAudit, ReviewRegistrations, ConfigureRegistration, ManagePlans, ManageSubscriptions
        }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> All = Company.Concat(Staff)
        .Concat([ChangePassword, Logout, Memberships, ReadSession, SubmitRegistration]).ToFrozenSet(StringComparer.Ordinal);

    public static FrozenSet<string> Delegable(RoleArea area) => area == RoleArea.Company ? Company : Staff;
}
