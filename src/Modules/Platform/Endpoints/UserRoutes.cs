using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class UserRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var company = routes.MapGroup("/api/v1/users").WithTags("Company users");
        company.MapGet("/", async (UserManagement users, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await users.ListCompanyAsync(page, ct)))
            .RequireAuthorization(Permissions.ReadUsers)
            .WithSummary("List users in the active organization").Produces<CompanyUserView[]>();

        company.MapPost("/", async (ProvisionUserRequest body, UserManagement users, CancellationToken ct) =>
            RespondCompany(await users.ProvisionCompanyAsync(body.Email, body.TemporaryPassword, ct)))
            .RequireAuthorization(Permissions.ManageUsers)
            .WithSummary("Provision or attach a user in the active organization").Produces<CompanyUserView>();

        company.MapPost("/{membershipId:guid}/disable",
            async (Guid membershipId, UserManagement users, CancellationToken ct) =>
                RespondStatus(await users.SetCompanyUserDisabledAsync(membershipId, disable: true, ct)))
            .RequireAuthorization(Permissions.ManageUsers)
            .WithSummary("Disable a user membership in the active organization").Produces(204);

        company.MapPost("/{membershipId:guid}/reactivate",
            async (Guid membershipId, UserManagement users, CancellationToken ct) =>
                RespondStatus(await users.SetCompanyUserDisabledAsync(membershipId, disable: false, ct)))
            .RequireAuthorization(Permissions.ManageUsers)
            .WithSummary("Reactivate a user membership in the active organization").Produces(204);

        var staff = routes.MapGroup("/api/v1/staff-users").WithTags("DAFTech users");
        staff.MapGet("/", async (UserManagement users, CancellationToken ct, int page = 1) =>
            page is < 1 or > 1000000
                ? Error(400, "invalid_page")
                : Results.Ok(await users.ListStaffAsync(page, ct)))
            .RequireAuthorization(Permissions.ReadStaffUsers)
            .WithSummary("List DAFTech staff accounts").Produces<StaffUserView[]>();

        staff.MapPost("/", async (ProvisionUserRequest body, UserManagement users, CancellationToken ct) =>
            RespondStaff(await users.ProvisionStaffAsync(body.Email, body.TemporaryPassword, ct)))
            .RequireAuthorization(Permissions.ManageStaffUsers)
            .WithSummary("Provision a DAFTech staff account").Produces<StaffUserView>();

        staff.MapPost("/{accountId:guid}/disable",
            async (Guid accountId, UserManagement users, CancellationToken ct) =>
                RespondStatus(await users.SetStaffUserDisabledAsync(accountId, disable: true, ct)))
            .RequireAuthorization(Permissions.ManageStaffUsers)
            .WithSummary("Disable a DAFTech staff account").Produces(204);

        staff.MapPost("/{accountId:guid}/reactivate",
            async (Guid accountId, UserManagement users, CancellationToken ct) =>
                RespondStatus(await users.SetStaffUserDisabledAsync(accountId, disable: false, ct)))
            .RequireAuthorization(Permissions.ManageStaffUsers)
            .WithSummary("Reactivate a DAFTech staff account").Produces(204);
    }

    private static IResult RespondCompany(CompanyUserResult result) => result.Error switch
    {
        PlatformError.None => Results.Ok(result.User),
        _ => RespondStatus(result.Error)
    };

    private static IResult RespondStaff(StaffUserResult result) => result.Error switch
    {
        PlatformError.None => Results.Ok(result.User),
        _ => RespondStatus(result.Error)
    };

    private static IResult RespondStatus(PlatformError error) => error switch
    {
        PlatformError.Invalid => Error(400, "invalid_user"),
        PlatformError.Forbidden => Error(403, "permission_denied"),
        PlatformError.Missing => Error(404, "not_found"),
        PlatformError.Conflict => Error(409, "user_conflict"),
        PlatformError.Capacity => Error(409, "user_limit"),
        _ => Results.NoContent()
    };

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
