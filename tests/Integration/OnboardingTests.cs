using System.Net.Http.Json;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    private const string Applications = "/api/v1/registrations";
    private const string Review = "/api/v1/registration-review";
    private const string Form = "/api/v1/registration-settings";
    private const string Plans = "/api/v1/plans";
    private const string Subscriptions = "/api/v1/subscriptions";

    private async Task<T> ReadPage<T>(string path, Credentials actor) =>
        (await (await CallAsync(HttpMethod.Get, path, actor, 200)).Content.ReadFromJsonAsync<T>(Ct))!;

    private static ApplicationInput Application() =>
        new("Fixture", Guid.NewGuid().ToString("N"), "Representative", "0000000000", "Fixture");

    private async Task<PlanView> Publish(Credentials admin, int users = 2)
    {
        await CallAsync(HttpMethod.Post, Plans, admin, 204, new PlanInput("Monthly", 100m, 30, users));
        return Assert.Single(await ReadPage<PlanView[]>(Plans, admin));
    }

    [Fact]
    public async Task RepresentativeVerifiesBeforeApplyingAndApprovalCreatesOnlyOneAdministrator()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        await PostAsync("start-registration", new { email }, 202);
        var code = _site.Code;
        await PostAsync("login", new { email, password = _password }, 401);
        await PostAsync("complete-registration", new { email, code = "invalid", newPassword = _password }, 400);
        await PostAsync("complete-registration", new { email, code, newPassword = _password }, 204);
        await PostAsync("complete-registration", new { email, code, newPassword = _password }, 400);
        var applicant = await MemberLoginAsync(email);
        await CallAsync(HttpMethod.Get, Review, applicant, 403);
        await CallAsync(HttpMethod.Get, Applications, admin, 403);
        await CallAsync(HttpMethod.Get, Plans, applicant, 403);
        await CallAsync(HttpMethod.Get, Applications, null, 401);
        await CallAsync(HttpMethod.Get, Applications + "?page=0", applicant, 400);
        var form = Application();
        await CallAsync(HttpMethod.Post, Applications, applicant, 400, form with { Phone = null });
        await CallAsync(HttpMethod.Post, Applications, applicant, 204, form);
        await CallAsync(HttpMethod.Post, Applications, applicant, 409, form);
        Assert.Empty((await ProfileAsync(applicant)).Companies);
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Review, admin));
        var other = Email();
        await RegisterAsync(other, _password);
        Assert.Empty(await ReadPage<ApplicationView[]>(Applications, await MemberLoginAsync(other)));
        var plan = await Publish(admin);
        var decision = new Decision(entry.Version, plan.Id);
        var approve = $"{Review}/{entry.Id}/approve";
        await CallAsync(HttpMethod.Post, approve, applicant, 403, decision);
        await CallAsync(HttpMethod.Post, approve, admin, 400, new Decision(entry.Version));
        await CallAsync(HttpMethod.Post, approve, admin, 204, decision);
        await CallAsync(HttpMethod.Post, approve, admin, 409, decision);
        await CallAsync(HttpMethod.Post, $"{Review}/{entry.Id}/reject", admin, 409,
            new Decision(entry.Version, Reason: "Late"));
        var member = Assert.Single((await ProfileAsync(applicant)).Companies);
        var scoped = await MemberLoginAsync(email, member.MembershipId);
        var profile = await ProfileAsync(scoped);
        Assert.All(Permissions.Company, p => Assert.Contains(p, profile.Permissions));
        Assert.DoesNotContain(Permissions.ManageOrganizations, profile.Permissions);
        await using var db = _site.Open();
        var org = await db.Organizations.SingleAsync(Ct);
        Assert.Equal(plan.Id, org.PlanId);
        var record = await db.Registrations.SingleAsync(Ct);
        Assert.Equal((await db.Grants.SingleAsync(Ct)).AccountId, record.SubmitterId);
        Assert.NotNull(record.ReviewerId);
        Assert.NotNull(record.DecidedAt);
        Assert.Single(await db.StaffAuditLogs.Where(a => a.Action == "registration.approved").ToListAsync(Ct));
        await using var company = _site.OpenCompany(db, org.Id);
        Assert.Equal(member.MembershipId, (await company.Set<CompanyAssignment>().SingleAsync(Ct)).MemberId);
        Assert.Single(await company.Set<CompanyRole>().ToListAsync(Ct));
    }

    [Fact]
    public async Task FormConfigurationIsVersionedAndEnforcedAndRejectionPermitsResubmission()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        await RegisterAsync(email, _password);
        var actor = await MemberLoginAsync(email);
        var initial = await ReadPage<FormRules>(Form, admin);
        await CallAsync(HttpMethod.Put, Form, actor, 403, initial);
        await CallAsync(HttpMethod.Put, Form, admin, 400, initial with { Address = "invalid" });
        var rules = initial with { Address = "hidden", License = "required", Phone = "optional" };
        await CallAsync(HttpMethod.Put, Form, admin, 204, rules);
        await CallAsync(HttpMethod.Put, Form, admin, 409, initial);
        var form = Application() with { Phone = null, License = "Fixture" };
        await CallAsync(HttpMethod.Post, Applications, actor, 400, form);
        form = form with { Address = null };
        await CallAsync(HttpMethod.Post, Applications, actor, 204, form);
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Applications, actor));
        var path = $"{Review}/{entry.Id}/reject";
        await CallAsync(HttpMethod.Post, path, admin, 400, new Decision(entry.Version));
        await CallAsync(HttpMethod.Post, path, admin, 204, new Decision(entry.Version, Reason: "Review details"));
        Assert.Empty((await ProfileAsync(actor)).Companies);
        await CallAsync(HttpMethod.Post, Applications, actor, 204, form);
        Assert.Equal(2, (await ReadPage<ApplicationView[]>(Applications, actor)).Length);
    }

    [Fact]
    public async Task ApprovalRechecksTheVerifiedAccountAndCurrentPlan()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        var user = await RegisterAsync(email, _password);
        var actor = await MemberLoginAsync(email);
        await CallAsync(HttpMethod.Post, Applications, actor, 204, Application());
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Review, admin));
        var path = $"{Review}/{entry.Id}/approve";
        await CallAsync(HttpMethod.Post, Plans, admin, 400, new PlanInput("Invalid", -1, 0, 0));
        await CallAsync(HttpMethod.Post, Plans, admin, 400, new { name = "Missing price", termDays = 30, maxUsers = 1 });
        await CallAsync(HttpMethod.Post, Plans, admin, 400, new PlanInput("Precision", 1.001m, 30, 1));
        var plan = await Publish(admin);
        var decision = new Decision(entry.Version, plan.Id);
        await using var db = _site.Open();
        var account = await db.Users.SingleAsync(a => a.Id == user, Ct);
        account.EmailConfirmed = false;
        await db.SaveChangesAsync(Ct);
        await CallAsync(HttpMethod.Post, path, admin, 409, decision);
        account.EmailConfirmed = true;
        await db.SaveChangesAsync(Ct);
        await CallAsync(HttpMethod.Put, $"{Plans}/{plan.Id}", admin, 204, new PlanAvailability(false, plan.Version));
        await CallAsync(HttpMethod.Post, path, admin, 400, decision);
        Assert.False(await db.Organizations.AnyAsync(Ct));
        Assert.False(await db.Grants.AnyAsync(Ct));
    }

    [Fact]
    public async Task GraceEndsAfterSevenDaysAndOnlyAffectsTheLapsedCompany()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        var user = await RegisterAsync(email, _password);
        var applicant = await MemberLoginAsync(email);
        var plan = await Publish(admin);
        await CallAsync(HttpMethod.Post, Applications, applicant, 204, Application());
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Review, admin));
        await CallAsync(HttpMethod.Post, $"{Review}/{entry.Id}/approve", admin, 204, new Decision(entry.Version, plan.Id));
        var member = Assert.Single((await ProfileAsync(applicant)).Companies);
        var other = await AddMemberAsync(user);
        var scoped = await MemberLoginAsync(email, member.MembershipId);
        var sub = (await ReadPage<SubscriptionView[]>(Subscriptions, admin)).Single(s => s.PlanId == plan.Id);
        var today = Organization.Today(_site.Clock.GetUtcNow());
        var path = $"{Subscriptions}/{sub.Id}";
        var change = new SubscriptionChange("renew", "correction", sub.Version, RenewalDate: today.AddDays(-6));
        await CallAsync(HttpMethod.Put, path, scoped, 403, change);
        await CallAsync(HttpMethod.Put, path, admin, 204, change);
        await CallAsync(HttpMethod.Put, path, admin, 409, change);
        Assert.Equal("Grace", Assert.Single(await ReadPage<ApplicationView[]>(Applications, applicant)).Subscription);
        await CallAsync(HttpMethod.Get, SettingsPath, scoped, 200);
        _site.Clock.Advance(TimeSpan.FromDays(1));
        var fresh = await MemberLoginAsync(email);
        Assert.Equal("Suspended", Assert.Single(await ReadPage<ApplicationView[]>(Applications, fresh)).Subscription);
        Assert.Equal(other.Id, Assert.Single((await ProfileAsync(fresh)).Companies).MembershipId);
        await PostAsync("login", new { email, password = _password, membershipId = member.MembershipId }, 401);
        await PostAsync("refresh", new { scoped.RefreshToken }, 401);
        var reviewer = await ReadAsync(await PostAsync("refresh", new { admin.RefreshToken }, 200));
        var current = (await ReadPage<SubscriptionView[]>(Subscriptions, reviewer)).Single(s => s.Id == sub.Id);
        await CallAsync(HttpMethod.Put, path, reviewer, 204,
            new SubscriptionChange("renew", "renewal", current.Version, RenewalDate: today.AddDays(31)));
        Assert.Equal("Active", Assert.Single(await ReadPage<ApplicationView[]>(Applications, fresh)).Subscription);
        await MemberLoginAsync(email, member.MembershipId);
        await using var db = _site.Open();
        var renewal = await db.StaffAuditLogs.OrderByDescending(log => log.OccurredAt)
            .FirstAsync(log => log.Action == "subscription.renew", Ct);
        Assert.Contains("renewal", renewal.ChangesJson);
    }

    [Fact]
    public async Task DirectCompaniesRequireAPlanBeforeAddingUsersWhileExistingCompaniesKeepAccess()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        var account = await RegisterAsync(email, _password);
        await using var db = _site.Open();
        var existing = Organization.Create("Existing", Guid.NewGuid().ToString("N"), _site.Clock.GetUtcNow());
        var direct = Organization.Create("Direct", Guid.NewGuid().ToString("N"), _site.Clock.GetUtcNow());
        db.AddRange(existing, direct);
        // The additive migration sets this flag to false for pre-existing rows only.
        db.Entry(existing).Property(o => o.PlanRequired).CurrentValue = false;
        await db.SaveChangesAsync(Ct);
        var legacyGrant = await AddMemberAsync(account, existing.Id);
        await AddRoleAsync(legacyGrant, "Manager", Permissions.ManageUsers);
        var actor = await MemberLoginAsync(email, legacyGrant.Id);
        await CallAsync(HttpMethod.Post, UsersPath, actor, 200, new ProvisionUserRequest(Email(), Password()));
        var rows = await ReadPage<SubscriptionView[]>(Subscriptions, admin);
        Assert.Equal("Legacy", rows.Single(s => s.Id == existing.Id).Status);
        var row = rows.Single(s => s.Id == direct.Id);
        Assert.Equal("Unassigned", row.Status);
        Assert.False(await SubscriptionAccess.CanAddAsync(db, direct.Id, _site.Clock.GetUtcNow(), Ct));
        var plan = await Publish(admin, users: 1);
        await CallAsync(HttpMethod.Put, $"{Subscriptions}/{direct.Id}", admin, 204,
            new SubscriptionChange("assign", "initial", row.Version, plan.Id));
        db.ChangeTracker.Clear();
        Assert.True(await SubscriptionAccess.CanAddAsync(db, direct.Id, _site.Clock.GetUtcNow(), Ct));
        await CallAsync(HttpMethod.Put, $"{Subscriptions}/{existing.Id}", admin, 409,
            new SubscriptionChange("assign", "initial", rows.Single(s => s.Id == existing.Id).Version, plan.Id));
    }

    [Fact]
    public async Task UserLimitIncludesAdministratorAndReactivationAndSuspensionRevokesTheSession()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        await RegisterAsync(email, _password);
        var actor = await MemberLoginAsync(email);
        await CallAsync(HttpMethod.Post, Applications, actor, 204, Application());
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Review, admin));
        var plan = await Publish(admin);
        await CallAsync(HttpMethod.Post, $"{Review}/{entry.Id}/approve", admin, 204, new Decision(entry.Version, plan.Id));
        var member = Assert.Single((await ProfileAsync(actor)).Companies);
        var scoped = await MemberLoginAsync(email, member.MembershipId);
        var response = await CallAsync(HttpMethod.Post, UsersPath, scoped, 200, new ProvisionUserRequest(Email(), Password()));
        var second = (await response.Content.ReadFromJsonAsync<CompanyUserView>(Ct))!;
        await CallAsync(HttpMethod.Post, UsersPath, scoped, 409, new ProvisionUserRequest(Email(), Password()));
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{second.MembershipId}/disable", scoped, 204);
        await CallAsync(HttpMethod.Post, UsersPath, scoped, 200, new ProvisionUserRequest(Email(), Password()));
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{second.MembershipId}/reactivate", scoped, 409);
        var sub = Assert.Single(await ReadPage<SubscriptionView[]>(Subscriptions, admin));
        var path = $"{Subscriptions}/{sub.Id}";
        await CallAsync(HttpMethod.Put, path, admin, 400, new SubscriptionChange("suspend", "", sub.Version));
        await CallAsync(HttpMethod.Put, path, admin, 204, new SubscriptionChange("suspend", "policy", sub.Version));
        await GetAsync("me", scoped, 401);
        sub = Assert.Single(await ReadPage<SubscriptionView[]>(Subscriptions, admin));
        await CallAsync(HttpMethod.Put, path, admin, 204, new SubscriptionChange("restore", "correction", sub.Version));
        await MemberLoginAsync(email, member.MembershipId);
    }
}
