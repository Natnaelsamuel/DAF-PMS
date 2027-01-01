using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class OrganizationRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/organizations").WithTags("Organizations");

        group.MapGet("/", async (OrganizationManagement orgs, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await orgs.ListAsync(page, ct)))
            .RequireAuthorization(Permissions.ReadOrganizations)
            .WithSummary("List organizations in name order").Produces<OrganizationView[]>();

        group.MapGet("/{id:guid}", async (Guid id, OrganizationManagement orgs, CancellationToken ct) =>
            await orgs.GetAsync(id, ct) is { } org ? Results.Ok(org) : Error(404, "not_found"))
            .RequireAuthorization(Permissions.ReadOrganizations)
            .WithSummary("Get an organization by ID").Produces<OrganizationView>();

        group.MapPost("/", async (OrganizationCreate body, OrganizationManagement orgs, CancellationToken ct) =>
            Respond(await orgs.CreateAsync(body.Name, body.Tin, ct)))
            .RequireAuthorization(Permissions.ManageOrganizations)
            .WithSummary("Create an organization").Produces<OrganizationView>();

        group.MapPut("/{id:guid}", async (Guid id, OrganizationUpdate body, OrganizationManagement orgs, CancellationToken ct) =>
            Respond(await orgs.UpdateAsync(id, body.Name, body.Tin, body.Version, ct)))
            .RequireAuthorization(Permissions.ManageOrganizations)
            .WithSummary("Update an organization using its current version").Produces<OrganizationView>();

        group.MapPost("/{id:guid}/deactivate",
            async (Guid id, OrganizationStatusChange body, OrganizationManagement orgs, CancellationToken ct) =>
                Respond(await orgs.SetStatusAsync(id, deactivate: true, body.Version, ct)))
            .RequireAuthorization(Permissions.ManageOrganizations)
            .WithSummary("Deactivate an organization and revoke its sessions").Produces<OrganizationView>();

        group.MapPost("/{id:guid}/reactivate",
            async (Guid id, OrganizationStatusChange body, OrganizationManagement orgs, CancellationToken ct) =>
                Respond(await orgs.SetStatusAsync(id, deactivate: false, body.Version, ct)))
            .RequireAuthorization(Permissions.ManageOrganizations)
            .WithSummary("Reactivate a deactivated organization").Produces<OrganizationView>();
    }

    private static IResult Respond(OrganizationResult result) => result.Error switch
    {
        PlatformError.Invalid => Error(400, "invalid_organization"),
        PlatformError.Forbidden => Error(403, "permission_denied"),
        PlatformError.Missing => Error(404, "not_found"),
        PlatformError.Conflict => Error(409, "organization_conflict"),
        _ => Results.Ok(result.Organization)
    };

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
