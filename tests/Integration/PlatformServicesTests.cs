using System.Net.Http.Json;
using DafPms.Host;
using DafPms.Modules.Platform.Contracts;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    private const string OrganizationsPath = "/api/v1/organizations";
    private const string UsersPath = "/api/v1/users";
    private const string StaffUsersPath = "/api/v1/staff-users";
    private const string SettingsPath = "/api/v1/organization/settings";
    private const string AuditPath = "/api/v1/audit-logs";
    private const string StaffAuditPath = "/api/v1/staff-audit-logs";

    [Fact]
    public async Task OrganizationLifecycleEnforcesTinUniquenessConcurrencyAndRevokesSessionsOnDeactivate()
    {
        var admin = await SignInAsBootstrapAdminAsync();

        // Validation: missing TIN or name fails.
        await CallAsync(HttpMethod.Post, OrganizationsPath, admin, 400, new OrganizationCreate("Acme", ""));
        await CallAsync(HttpMethod.Post, OrganizationsPath, admin, 400, new OrganizationCreate("", "TIN-100"));

        // Create and duplicate TIN conflict.
        using var createdResponse = await CallAsync(HttpMethod.Post, OrganizationsPath, admin, 200,
            new OrganizationCreate("Addis Homes", "TIN-100"));
        var org = (await createdResponse.Content.ReadFromJsonAsync<OrganizationView>(Ct))!;
        Assert.Equal("Active", org.Status);
        await CallAsync(HttpMethod.Post, OrganizationsPath, admin, 409,
            new OrganizationCreate("Other Homes", " tin-100 "));

        // Update and stale version conflict.
        using var updatedResponse = await CallAsync(HttpMethod.Put, $"{OrganizationsPath}/{org.Id}", admin, 200,
            new OrganizationUpdate("Addis Homes PLC", "TIN-100", org.Version));
        var updated = (await updatedResponse.Content.ReadFromJsonAsync<OrganizationView>(Ct))!;
        Assert.Equal("Addis Homes PLC", updated.Name);
        await CallAsync(HttpMethod.Put, $"{OrganizationsPath}/{org.Id}", admin, 409,
            new OrganizationUpdate("Stale Write", "TIN-100", org.Version));

        // Attach a company user and sign in.
        var memberEmail = Email();
        var memberAccount = await RegisterAsync(memberEmail, _password);
        var grant = await AddMemberAsync(memberAccount, org.Id);
        await AddRoleAsync(grant, "Reader", Permissions.ReadSettings);
        var memberSession = await MemberLoginAsync(memberEmail, grant.Id);
        await CallAsync(HttpMethod.Get, SettingsPath, memberSession, 200);
        await CallAsync(HttpMethod.Get, OrganizationsPath, memberSession, 403);

        // Deactivate revokes active session and blocks new login.
        using var deactivatedResponse = await CallAsync(HttpMethod.Post, $"{OrganizationsPath}/{org.Id}/deactivate",
            admin, 200, new OrganizationStatusChange(updated.Version));
        var deactivated = (await deactivatedResponse.Content.ReadFromJsonAsync<OrganizationView>(Ct))!;
        Assert.Equal("Deactivated", deactivated.Status);
        await CallAsync(HttpMethod.Get, SettingsPath, memberSession, 401);
        await PostAsync("refresh", new { memberSession.RefreshToken }, 401);
        await PostAsync("login", new { email = memberEmail, password = _password, membershipId = grant.Id }, 401);

        // Reactivate restores login.
        await CallAsync(HttpMethod.Post, $"{OrganizationsPath}/{org.Id}/reactivate",
            admin, 200, new OrganizationStatusChange(deactivated.Version));
        var restored = await MemberLoginAsync(memberEmail, grant.Id);
        await CallAsync(HttpMethod.Get, SettingsPath, restored, 200);

        // Staff audit logs recorded organization lifecycle.
        using var auditResponse = await CallAsync(HttpMethod.Get, StaffAuditPath, admin, 200);
        var audits = (await auditResponse.Content.ReadFromJsonAsync<AuditLogView[]>(Ct))!;
        Assert.Contains(audits, a => a.Action == "organization.created" && a.EntityId == org.Id.ToString());
        Assert.Contains(audits, a => a.Action == "organization.deactivated" && a.EntityId == org.Id.ToString());
        Assert.All(audits, a => Assert.DoesNotContain(org.Tin, a.ChangesJson));
    }

    [Fact]
    public async Task CompanyAndStaffUserManagementEnforcesIsolationForcePasswordChangeAndRevocation()
    {
        var admin = await SignInAsBootstrapAdminAsync();

        // Provision a DAFTech staff account with temporary password.
        var staffEmail = Email();
        var tempPass = Password();
        using var staffCreated = await CallAsync(HttpMethod.Post, StaffUsersPath, admin, 200,
            new ProvisionUserRequest(staffEmail, tempPass));
        var staffUser = (await staffCreated.Content.ReadFromJsonAsync<StaffUserView>(Ct))!;
        Assert.True(staffUser.MustChangePassword);
        Assert.False(staffUser.EmailConfirmed);
        await CallAsync(HttpMethod.Post, StaffUsersPath, admin, 409, new ProvisionUserRequest(staffEmail, tempPass));

        // Verify email and verify forced password change.
        await PostAsync("verify-email", new { email = staffEmail, code = _site.Code }, 204);
        var tempSession = await LoginWithPasswordAsync(staffEmail, tempPass);
        Assert.True(tempSession.MustChangePassword);
        var nextStaffPass = Password();
        await PostAsync("change-password", new { currentPassword = tempPass, newPassword = nextStaffPass }, 204, tempSession);
        var staffSession = await LoginWithPasswordAsync(staffEmail, nextStaffPass);
        Assert.False(staffSession.MustChangePassword);

        // Disable staff user revokes session.
        await CallAsync(HttpMethod.Post, $"{StaffUsersPath}/{staffUser.AccountId}/disable", admin, 204);
        await PostAsync("refresh", new { staffSession.RefreshToken }, 401);
        await PostAsync("login", new { email = staffEmail, password = nextStaffPass }, 401);
        await CallAsync(HttpMethod.Post, $"{StaffUsersPath}/{staffUser.AccountId}/reactivate", admin, 204);
        await HealthAsync(staffSession, 401);
        await LoginWithPasswordAsync(staffEmail, nextStaffPass);

        // Company user provisioning and isolation.
        var managerAccount = await RegisterAsync(Email(), _password);
        var managerGrant = await AddMemberAsync(managerAccount);
        await AddRoleAsync(managerGrant, "Admin", Permissions.Company.ToArray());
        var otherOrgGrant = await AddMemberAsync(await RegisterAsync(Email(), _password));
        var managerToken = await MemberLoginAsync(await EmailOfAsync(managerAccount), managerGrant.Id);

        // Provision a new company user.
        var newUserEmail = Email();
        var newUserPass = Password();
        using var companyCreated = await CallAsync(HttpMethod.Post, UsersPath, managerToken, 200,
            new ProvisionUserRequest(newUserEmail, newUserPass));
        var companyUser = (await companyCreated.Content.ReadFromJsonAsync<CompanyUserView>(Ct))!;
        Assert.True(companyUser.MustChangePassword);
        await CallAsync(HttpMethod.Post, UsersPath, managerToken, 409,
            new ProvisionUserRequest(newUserEmail, newUserPass));

        // Cannot disable self or foreign org member.
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{managerGrant.Id}/disable", managerToken, 403);
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{otherOrgGrant.Id}/disable", managerToken, 404);

        // Disable company user revokes membership login.
        await PostAsync("verify-email", new { email = newUserEmail, code = _site.Code }, 204);
        var uTemp = await LoginWithPasswordAsync(newUserEmail, newUserPass);
        var uNext = Password();
        await PostAsync("change-password", new { currentPassword = newUserPass, newPassword = uNext }, 204, uTemp);
        var uSession = await LoginWithPasswordAsync(newUserEmail, uNext, companyUser.MembershipId);
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{companyUser.MembershipId}/disable", managerToken, 204);
        await PostAsync("refresh", new { uSession.RefreshToken }, 401);
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{companyUser.MembershipId}/reactivate", managerToken, 204);
        await HealthAsync(uSession, 401);
        await LoginWithPasswordAsync(newUserEmail, uNext, companyUser.MembershipId);

        // Company audit log sees only its own entries.
        using var auditRes = await CallAsync(HttpMethod.Get, AuditPath, managerToken, 200);
        var companyAudits = (await auditRes.Content.ReadFromJsonAsync<AuditLogView[]>(Ct))!;
        Assert.Contains(companyAudits, a => a.Action == "user.provisioned");
        Assert.Contains(companyAudits, a => a.Action == "user.disabled");
        Assert.Contains(companyAudits, a => a.Action == "user.reactivated");
        Assert.All(companyAudits, a => Assert.DoesNotContain(newUserEmail, a.ChangesJson));
    }

    [Fact]
    public async Task SettingsAreIsolatedPerOrganizationAndEnforceOptimisticConcurrency()
    {
        var org1Email = Email();
        var org2Email = Email();
        var grant1 = await AddMemberAsync(await RegisterAsync(org1Email, _password));
        var grant2 = await AddMemberAsync(await RegisterAsync(org2Email, _password));
        await AddRoleAsync(grant1, "SettingsAdmin", Permissions.ReadSettings, Permissions.ManageSettings);
        await AddRoleAsync(grant2, "SettingsReader", Permissions.ReadSettings);
        var token1 = await MemberLoginAsync(org1Email, grant1.Id);
        var token2 = await MemberLoginAsync(org2Email, grant2.Id);

        using var initial = await CallAsync(HttpMethod.Get, SettingsPath, token1, 200);
        var defaults = (await initial.Content.ReadFromJsonAsync<OrganizationSettingsView>(Ct))!;
        Assert.Equal("ETB", defaults.DefaultCurrency);
        Assert.Equal("en", defaults.DefaultLanguage);

        await CallAsync(HttpMethod.Put, SettingsPath, token1, 400,
            new OrganizationSettingsUpdate("Acme", "INVALID", "en", "Africa/Addis_Ababa", null));
        await CallAsync(HttpMethod.Put, SettingsPath, token2, 403,
            new OrganizationSettingsUpdate("Blocked", "ETB", "en", "Africa/Addis_Ababa", null));

        using var savedRes = await CallAsync(HttpMethod.Put, SettingsPath, token1, 200,
            new OrganizationSettingsUpdate("Bole Properties", "ETB", "am", "Africa/Addis_Ababa", null));
        var saved = (await savedRes.Content.ReadFromJsonAsync<OrganizationSettingsView>(Ct))!;
        Assert.Equal("Bole Properties", saved.DisplayName);
        Assert.Equal("am", saved.DefaultLanguage);

        // Stale or missing version fails with 409.
        await CallAsync(HttpMethod.Put, SettingsPath, token1, 409,
            new OrganizationSettingsUpdate("Stale", "ETB", "en", "Africa/Addis_Ababa", null));

        // Second organization still sees its own defaults.
        using var org2Res = await CallAsync(HttpMethod.Get, SettingsPath, token2, 200);
        var org2Settings = (await org2Res.Content.ReadFromJsonAsync<OrganizationSettingsView>(Ct))!;
        Assert.Equal("", org2Settings.DisplayName);
        Assert.Equal("en", org2Settings.DefaultLanguage);
    }

    [Fact]
    public async Task NumberingServiceProducesUniqueSequentialNumbersPerOrganizationAndOutboxDispatches()
    {
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var runner = _site.Services.GetRequiredService<OrganizationJobRunner>();

        var numbersA = new List<long>();
        for (var i = 0; i < 5; i++)
        {
            await runner.RunAsync(orgA, async (services, ct) =>
            {
                var next = await services.GetRequiredService<INumberingService>().NextAsync("lease", ct);
                numbersA.Add(next);
            }, Ct);
        }

        string formattedB = "";
        await runner.RunAsync(orgB, async (services, ct) =>
        {
            formattedB = await services.GetRequiredService<INumberingService>().NextFormattedAsync("lease", "LSE", 4, ct);
        }, Ct);

        Assert.Equal([1L, 2L, 3L, 4L, 5L], numbersA);
        Assert.Equal("LSE-0001", formattedB);

        // Enqueue and dispatch outbox message scoped to orgA.
        await runner.RunAsync(orgA, async (services, ct) =>
            await services.GetRequiredService<IOutboxWriter>().EnqueueAsync("lease.activated", new { Number = "LSE-0001" }, ct), Ct);

        var received = new List<string>();
        int countA = 0, countB = 0;
        await runner.RunAsync(orgA, async (services, ct) =>
        {
            countA = await services.GetRequiredService<OutboxService>().DispatchPendingAsync((msg, _) =>
            {
                received.Add($"{msg.OrganizationId}:{msg.EventType}");
                return Task.CompletedTask;
            }, 10, ct);
        }, Ct);
        await runner.RunAsync(orgB, async (services, ct) =>
        {
            countB = await services.GetRequiredService<OutboxService>().DispatchPendingAsync((_, _) => Task.CompletedTask, 10, ct);
        }, Ct);

        Assert.Equal(1, countA);
        Assert.Equal(0, countB);
        Assert.Single(received, $"{orgA}:lease.activated");
    }

    private async Task<Credentials> SignInAsBootstrapAdminAsync()
    {
        Assert.True(await BootstrapAsync(_email, _password));
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        var temporary = await LoginAsync();
        var next = Password();
        await PostAsync("change-password", new { currentPassword = _password, newPassword = next }, 204, temporary);
        return await LoginAsync(password: next);
    }

    private async Task<Credentials> LoginWithPasswordAsync(string email, string password, Guid? membershipId = null) =>
        await ReadAsync(await PostAsync("login", new { email, password, membershipId }, 200));

    private async Task<string> EmailOfAsync(Guid accountId)
    {
        await using var db = _site.Open();
        return (await db.Users.AsNoTracking().SingleAsync(u => u.Id == accountId, Ct)).Email!;
    }
}
