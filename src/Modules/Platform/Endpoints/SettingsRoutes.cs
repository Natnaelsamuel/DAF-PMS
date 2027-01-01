using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class SettingsRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/organization/settings").WithTags("Organization settings");

        group.MapGet("/", async (SettingsManagement settings, CancellationToken ct) =>
            Results.Ok(await settings.GetAsync(ct)))
            .RequireAuthorization(Permissions.ReadSettings)
            .WithSummary("Read settings for the active organization").Produces<OrganizationSettingsView>();

        group.MapPut("/", async (OrganizationSettingsUpdate body, SettingsManagement settings, CancellationToken ct) =>
            Respond(await settings.UpdateAsync(body, ct)))
            .RequireAuthorization(Permissions.ManageSettings)
            .WithSummary("Update settings for the active organization").Produces<OrganizationSettingsView>();
    }

    private static IResult Respond(SettingsResult result) => result.Error switch
    {
        PlatformError.Invalid => Error(400, "invalid_settings"),
        PlatformError.Forbidden => Error(403, "permission_denied"),
        PlatformError.Missing => Error(404, "not_found"),
        PlatformError.Conflict => Error(409, "settings_conflict"),
        _ => Results.Ok(result.Settings)
    };

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
