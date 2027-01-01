using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DafPms.Modules.Platform.Endpoints;

internal static class OnboardingRoutes
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1").WithTags("Company onboarding");
        api.MapGet("/registrations/form", (Onboarding feature, CancellationToken ct) => feature.FormAsync(ct))
            .RequireAuthorization(Permissions.SubmitRegistration);
        api.MapGet("/registrations", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.MineAsync(page, ct))).RequireAuthorization(Permissions.SubmitRegistration);
        api.MapPost("/registrations", async (ApplicationInput body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.SubmitAsync(body, ct))).RequireAuthorization(Permissions.SubmitRegistration);

        api.MapGet("/registration-settings", (Onboarding feature, CancellationToken ct) => feature.FormAsync(ct))
            .RequireAuthorization(Permissions.ConfigureRegistration);
        api.MapPut("/registration-settings", async (FormRules body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.ConfigureAsync(body, ct))).RequireAuthorization(Permissions.ConfigureRegistration);

        var review = api.MapGroup("/registration-review").RequireAuthorization(Permissions.ReviewRegistrations);
        review.MapGet("/", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.ReviewAsync(page, ct)));
        review.MapGet("/plans", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.PlansAsync(page, true, ct)));
        review.MapPost("/{id:guid}/approve", async (Guid id, Decision body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.ApproveAsync(id, body, ct)));
        review.MapPost("/{id:guid}/reject", async (Guid id, Decision body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.RejectAsync(id, body, ct)));

        var plans = api.MapGroup("/plans").RequireAuthorization(Permissions.ManagePlans);
        plans.MapGet("/", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.PlansAsync(page, false, ct)));
        plans.MapPost("/", async (PlanInput body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.PublishAsync(body, ct)));
        plans.MapPut("/{id:guid}", async (Guid id, PlanAvailability body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.AvailabilityAsync(id, body, ct)));

        var subscriptions = api.MapGroup("/subscriptions").RequireAuthorization(Permissions.ManageSubscriptions);
        subscriptions.MapGet("/", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.SubscriptionsAsync(page, ct)));
        subscriptions.MapGet("/plans", (Onboarding feature, CancellationToken ct, int page = 1) =>
            List(page, () => feature.PlansAsync(page, true, ct)));
        subscriptions.MapPut("/{id:guid}", async (Guid id, SubscriptionChange body, Onboarding feature, CancellationToken ct) =>
            Respond(await feature.ChangeAsync(id, body, ct)));
    }

    private static async Task<IResult> List<T>(int page, Func<Task<T[]>> read) =>
        page is < 1 or > 1000000 ? Error(400, "invalid_page") : Results.Ok(await read());

    private static IResult Respond(OnboardingError error) => error switch
    {
        OnboardingError.None => Results.NoContent(),
        OnboardingError.Invalid => Error(400, "invalid_onboarding"),
        OnboardingError.Missing => Error(404, "not_found"),
        OnboardingError.Forbidden => Error(403, "permission_denied"),
        OnboardingError.Unverified => Error(409, "representative_unverified"),
        OnboardingError.Capacity => Error(409, "user_limit"),
        _ => Error(409, "onboarding_conflict")
    };

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
