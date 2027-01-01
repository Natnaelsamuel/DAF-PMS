using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed partial class OnboardingStore
{
    public Task<PlanView[]> PlansAsync(int page, bool availableOnly, CancellationToken ct) =>
        db.Plans.Where(p => !availableOnly || p.Available)
            .OrderByDescending(p => p.Available).ThenBy(p => p.NormalizedName).ThenBy(p => p.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(p => new PlanView(p.Id, p.Name, p.Price, p.Currency, p.TermDays, p.MaxUsers, p.Available, p.Version))
            .ToArrayAsync(ct);

    public Task<OnboardingError> PublishAsync(PlanInput input, CancellationToken ct) => WriteAsync(() =>
    {
        var plan = SubscriptionPlan.Publish(input.Name, input.Price!.Value, input.TermDays, input.MaxUsers);
        db.Plans.Add(plan);
        Audit("plan.published", "SubscriptionPlan", plan.Id.ToString(), new()
        {
            ["price"] = plan.Price, ["currency"] = plan.Currency, ["termDays"] = plan.TermDays, ["maxUsers"] = plan.MaxUsers
        });
        return Task.FromResult(OnboardingError.None);
    }, ct);

    public Task<OnboardingError> AvailabilityAsync(Guid id, PlanAvailability input, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var plan = await db.Plans.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (plan is null) return OnboardingError.Missing;
            if (!plan.Version.SequenceEqual(input.Version)) return OnboardingError.Conflict;
            if (plan.Available != input.Available)
            {
                plan.SetAvailability(input.Available);
                Audit(input.Available ? "plan.restored" : "plan.retired", "SubscriptionPlan", id.ToString());
            }
            return OnboardingError.None;
        }, ct);

    public async Task<SubscriptionView[]> SubscriptionsAsync(int page, CancellationToken ct)
    {
        var today = Organization.Today(clock.GetUtcNow());
        var rows = await (
            from org in db.Organizations.AsNoTracking()
            join p in db.Plans on org.PlanId equals p.Id into plans
            from plan in plans.DefaultIfEmpty()
            orderby org.NormalizedName, org.Id
            select new { Org = org, Plan = plan.Name, Max = (int?)plan.MaxUsers,
                Used = db.Grants.Count(g => g.OrganizationId == org.Id && !g.Disabled) }
        ).Skip((page - 1) * 50).Take(50).ToArrayAsync(ct);
        return rows.Select(x => new SubscriptionView(x.Org.Id, x.Org.Name, x.Org.SubscriptionStatus(today),
            x.Org.PlanId, x.Plan, x.Org.RenewalDate, x.Used, x.Max, x.Org.Version, x.Org.Suspended)).ToArray();
    }

    public Task<OnboardingError> ChangeAsync(Guid id, SubscriptionChange input, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var org = await SubscriptionAccess.LockAsync(db, id, ct);
            if (org is null) return OnboardingError.Missing;
            if (!org.Version.SequenceEqual(input.Version)) return OnboardingError.Conflict;
            var now = clock.GetUtcNow();
            var today = Organization.Today(now);
            var changes = new Dictionary<string, object?> { ["reason"] = input.Reason, ["oldPlan"] = org.PlanId,
                ["oldRenewal"] = org.RenewalDate, ["oldStatus"] = org.SubscriptionStatus(today) };
            switch (input.Action)
            {
                case "assign":
                case "renew":
                    var planId = input.PlanId ?? org.PlanId;
                    var plan = await db.Plans.SingleOrDefaultAsync(p => p.Id == planId, ct);
                    if (plan is null || (input.Action == "assign" && !plan.Available)) return OnboardingError.Invalid;
                    if (await db.Grants.CountAsync(g => g.OrganizationId == id && !g.Disabled, ct) > plan.MaxUsers)
                        return OnboardingError.Capacity;
                    changes["planName"] = plan.Name;
                    org.AssignPlan(plan, input.RenewalDate ?? today.AddDays(plan.TermDays), now);
                    break;
                case "suspend":
                    if (org.Suspended) return OnboardingError.Conflict;
                    org.Suspend(now);
                    break;
                case "restore":
                    if (!org.Suspended || org.RenewalDate <= today.AddDays(-Organization.GraceDays))
                        return OnboardingError.Invalid;
                    org.Restore(now);
                    break;
                default:
                    return OnboardingError.Invalid;
            }
            if (org.SubscriptionStatus(today) == "Suspended")
            {
                var sessions = await (from s in db.Sessions
                    join g in db.Grants on s.GrantId equals g.Id
                    where g.OrganizationId == id && s.RevokedAt == null select s).ToArrayAsync(ct);
                foreach (var session in sessions) session.Revoke(now);
            }
            changes["planId"] = org.PlanId;
            changes["renewal"] = org.RenewalDate;
            changes["status"] = org.SubscriptionStatus(today);
            Audit("subscription." + input.Action, "Organization", id.ToString(), changes);
            return OnboardingError.None;
        }, ct);
}

internal static class SubscriptionAccess
{
    // Serialize seat changes and plan changes on the same platform directory row.
    public static Task<Organization?> LockAsync(IdentityDatabase db, Guid id, CancellationToken ct) =>
        db.Organizations.FromSql($"SELECT * FROM [platform].[Organizations] WITH (UPDLOCK) WHERE [Id] = {id}")
            .SingleOrDefaultAsync(ct);

    public static async Task<bool> CanAddAsync(IdentityDatabase db, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var org = await LockAsync(db, id, ct);
        if (org is null || org.Status != OrganizationStatus.Active ||
            org.SubscriptionStatus(Organization.Today(now)) == "Suspended") return false;
        if (org.PlanId is null) return !org.PlanRequired;
        var maximum = await db.Plans.Where(p => p.Id == org.PlanId).Select(p => p.MaxUsers).SingleAsync(ct);
        return await db.Grants.CountAsync(g => g.OrganizationId == id && !g.Disabled, ct) < maximum;
    }
}
