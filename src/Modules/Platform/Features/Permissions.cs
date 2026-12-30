using System.Collections.Frozen;

namespace DafPms.Modules.Platform.Features;

internal enum RoleArea { Company, Staff }

internal static class Permissions
{
    public const string ChangePassword = "platform.password.change";
    public const string Logout = "platform.session.end";
    public const string Memberships = "platform.membership.list";
    public const string Health = "platform.health.read";
    public const string ReadRoles = "platform.roles.read";
    public const string ManageRoles = "platform.roles.manage";
    public const string AssignRoles = "platform.roles.assign";
    public const string ReadStaffRoles = "platform.staffroles.read";
    public const string ManageStaffRoles = "platform.staffroles.manage";
    public const string AssignStaffRoles = "platform.staffroles.assign";

    public static readonly FrozenSet<string> Company =
        new[] { ReadRoles, ManageRoles, AssignRoles }.ToFrozenSet(StringComparer.Ordinal);
    public static readonly FrozenSet<string> Staff =
        new[] { Health, ReadStaffRoles, ManageStaffRoles, AssignStaffRoles }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> All = Company.Concat(Staff)
        .Concat([ChangePassword, Logout, Memberships]).ToFrozenSet(StringComparer.Ordinal);

    public static FrozenSet<string> Delegable(RoleArea area) => area == RoleArea.Company ? Company : Staff;
}
