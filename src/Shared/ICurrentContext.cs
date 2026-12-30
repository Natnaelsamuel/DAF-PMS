namespace DafPms.Shared;

public interface ICurrentContext
{
    // A background job has no signed-in user.
    Guid? UserId { get; }

    // Access without an organization is an error, never an unrestricted scope.
    Guid OrganizationId { get; }

    IReadOnlySet<string> Permissions { get; }
}
