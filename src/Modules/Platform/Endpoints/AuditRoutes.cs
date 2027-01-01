using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class AuditRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/audit-logs", async (AuditManagement audit, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await audit.ListCompanyAsync(page, ct)))
            .WithTags("Audit logs")
            .RequireAuthorization(Permissions.ReadAudit)
            .WithSummary("List audit entries for the active organization").Produces<AuditLogView[]>();

        routes.MapGet("/api/v1/staff-audit-logs", async (AuditManagement audit, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await audit.ListStaffAsync(page, ct)))
            .WithTags("Audit logs")
            .RequireAuthorization(Permissions.ReadStaffAudit)
            .WithSummary("List platform-level audit entries").Produces<AuditLogView[]>();
    }

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
