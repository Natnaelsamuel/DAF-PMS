using DafPms.Shared;

namespace DafPms.Modules.Platform.Domain;

internal abstract class Role
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = null!;
    public string NormalizedName { get; private set; } = null!;
    public string[] Permissions { get; private set; } = [];
    public byte[] Version { get; private set; } = null!;

    public void Define(string name, string[] permissions)
    {
        Name = name;
        NormalizedName = name.ToUpperInvariant();
        Permissions = permissions.Order(StringComparer.Ordinal).ToArray();
    }
}

internal sealed class CompanyRole : Role, IOrganizationOwned
{
    public Guid OrganizationId { get; private set; }
}

internal sealed class StaffRole : Role;

internal abstract class RoleAssignment
{
    public Guid RoleId { get; private set; }
    public Guid MemberId { get; private set; }

    public void Assign(Guid roleId, Guid memberId)
    {
        RoleId = roleId;
        MemberId = memberId;
    }
}

// MemberId identifies a login grant in one company, or a staff account on the platform.
internal sealed class CompanyAssignment : RoleAssignment, IOrganizationOwned
{
    public Guid OrganizationId { get; private set; }
}

internal sealed class StaffAssignment : RoleAssignment;
