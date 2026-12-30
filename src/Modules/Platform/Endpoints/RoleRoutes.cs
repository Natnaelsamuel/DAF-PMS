using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class RoleRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        MapRoles(routes.MapGroup("/api/v1/roles").WithTags("Company roles"), RoleArea.Company,
            Permissions.ReadRoles, Permissions.ManageRoles, Permissions.AssignRoles);
        MapRoles(routes.MapGroup("/api/v1/staff-roles").WithTags("DAFTech roles"), RoleArea.Staff,
            Permissions.ReadStaffRoles, Permissions.ManageStaffRoles, Permissions.AssignStaffRoles);
    }

    private static void MapRoles(RouteGroupBuilder group, RoleArea area, string read, string manage, string assign)
    {
        var member = area == RoleArea.Company ? "company membership ID" : "DAFTech staff account ID";
        group.MapGet("/permissions", (RoleManagement roles) => roles.Available(area))
            .RequireAuthorization(read).WithSummary("List the permissions you can delegate in this scope");

        group.MapGet("/", async (RoleManagement roles, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await roles.ListAsync(area, page, ct)))
            .RequireAuthorization(read).WithSummary("List roles in name order").Produces<RoleView[]>();

        group.MapPost("/", async (RoleDefinition body, RoleManagement roles, CancellationToken ct) =>
            Respond(await roles.DefineAsync(area, null, body.Name, body.Permissions, null, ct)))
            .RequireAuthorization(manage).WithSummary("Create a role").Produces<RoleView>();

        group.MapPut("/{id:guid}", async (Guid id, RoleUpdate body, RoleManagement roles, CancellationToken ct) =>
            Respond(await roles.DefineAsync(area, id, body.Name, body.Permissions, body.Version, ct)))
            .RequireAuthorization(manage).WithSummary("Update a role using its current version").Produces<RoleView>();

        group.MapPut("/{id:guid}/members/{memberId:guid}",
            async (Guid id, Guid memberId, RoleManagement roles, CancellationToken ct) =>
                Respond(await roles.AssignAsync(area, id, memberId, false, ct)))
            .RequireAuthorization(assign).WithSummary($"Assign a role by {member}").Produces(204);

        group.MapDelete("/{id:guid}/members/{memberId:guid}",
            async (Guid id, Guid memberId, RoleManagement roles, CancellationToken ct) =>
                Respond(await roles.AssignAsync(area, id, memberId, true, ct)))
            .RequireAuthorization(assign).WithSummary($"Revoke a role by {member}").Produces(204);
    }

    private static IResult Respond(RoleResult result) => result.Error switch
    {
        RoleError.Invalid => Error(400, "invalid_role"),
        RoleError.Forbidden => Error(403, "permission_denied"),
        RoleError.Missing => Error(404, "not_found"),
        RoleError.Conflict => Error(409, "role_conflict"),
        _ => result.Role is null ? Results.NoContent() : Results.Ok(result.Role)
    };

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
