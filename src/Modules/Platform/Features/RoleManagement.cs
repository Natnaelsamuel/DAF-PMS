using DafPms.Modules.Platform.Domain;
using DafPms.Shared;

namespace DafPms.Modules.Platform.Features;

internal sealed record RoleDefinition(string? Name, string[]? Permissions);
internal sealed record RoleUpdate(string? Name, string[]? Permissions, byte[]? Version);
internal sealed record RoleView(Guid Id, string Name, string[] Permissions, byte[] Version)
{
    public static RoleView From(Role role) => new(role.Id, role.Name, role.Permissions, role.Version);
}

internal enum RoleError { None, Invalid, Forbidden, Missing, Conflict }
internal sealed record RoleResult(RoleError Error = RoleError.None, RoleView? Role = null);
internal sealed record RoleChange(RoleArea Area, Guid? RoleId, string Name, string[] Codes,
    byte[]? Version = null, Guid? MemberId = null, bool Remove = false)
{
    public string Required => (Area, MemberId.HasValue) switch
    {
        (RoleArea.Company, false) => Permissions.ManageRoles,
        (RoleArea.Company, true) => Permissions.AssignRoles,
        (RoleArea.Staff, false) => Permissions.ManageStaffRoles,
        _ => Permissions.AssignStaffRoles
    };

    // Check existing permissions too, so an editor cannot take over a more powerful role.
    public bool Allowed(IReadOnlySet<string> actor, Role? existing = null) =>
        actor.Contains(Required) && Codes.All(actor.Contains) &&
        (existing is null || existing.Permissions.All(actor.Contains));

    public RoleError CheckEdit(Role role, Guid actorMemberId, Guid[] members)
    {
        if (members.Contains(actorMemberId))
        {
            return RoleError.Forbidden;
        }
        return role.Version.SequenceEqual(Version!) ? RoleError.None : RoleError.Conflict;
    }

    public bool Unchanged(Role role) =>
        role.Name == Name && role.Permissions.SequenceEqual(Codes.Order(StringComparer.Ordinal));
}

internal interface IRoleStore
{
    Task<RoleView[]> ListAsync(RoleArea area, int page, CancellationToken ct);
    Task<RoleResult> WriteAsync(RoleChange change, CancellationToken ct);
}

internal sealed class RoleManagement(IRoleStore store, ICurrentContext current)
{
    public Task<RoleView[]> ListAsync(RoleArea area, int page, CancellationToken ct) =>
        store.ListAsync(area, page, ct);

    public string[] Available(RoleArea area) =>
        Permissions.Delegable(area).Where(current.Permissions.Contains).Order(StringComparer.Ordinal).ToArray();

    public Task<RoleResult> DefineAsync(RoleArea area, Guid? id, string? name, string[]? codes,
        byte[]? version, CancellationToken ct)
    {
        name = name?.Trim();
        var valid = Permissions.Delegable(area);
        if (name is not { Length: >= 1 and <= 100 } || name.Any(char.IsControl) ||
            codes is null || codes.Length > valid.Count || codes.Any(code => code is null || !valid.Contains(code)) ||
            codes.Distinct(StringComparer.Ordinal).Count() != codes.Length ||
            (id.HasValue && version is not { Length: 8 }))
        {
            return Task.FromResult(new RoleResult(RoleError.Invalid));
        }

        return WriteAsync(new RoleChange(area, id, name, codes, version), ct);
    }

    public Task<RoleResult> AssignAsync(RoleArea area, Guid id, Guid member, bool remove, CancellationToken ct) =>
        WriteAsync(new RoleChange(area, id, "", [], MemberId: member, Remove: remove), ct);

    private Task<RoleResult> WriteAsync(RoleChange change, CancellationToken ct) =>
        current.UserId is null || !change.Allowed(current.Permissions)
            ? Task.FromResult(new RoleResult(RoleError.Forbidden))
            : store.WriteAsync(change, ct);
}
