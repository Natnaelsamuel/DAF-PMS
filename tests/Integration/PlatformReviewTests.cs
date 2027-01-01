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
    [Fact]
    public async Task ProvisionedStaffCanUseOnlyAssignedPermissionsAndSeeNoCompanyAudit()
    {
        var administrator = await SignInAsBootstrapAdminAsync();
        var email = Email();
        var temporary = Password();
        var created = await CallAsync(HttpMethod.Post, StaffUsersPath, administrator, 200,
            new ProvisionUserRequest(email, temporary));
        var user = (await created.Content.ReadFromJsonAsync<StaffUserView>(Ct))!;
        await PostAsync("verify-email", new { email, code = _site.Code }, 204);
        var initial = await LoginWithPasswordAsync(email, temporary);
        var password = Password();
        await PostAsync("change-password", new { currentPassword = temporary, newPassword = password }, 204, initial);
        var before = await LoginWithPasswordAsync(email, password);
        await CallAsync(HttpMethod.Get, "/ready", before, 403);
        var role = await CreateAsync(Staff, administrator,
            new RoleDefinition("Service reader", [Permissions.Health, Permissions.ReadOrganizations]));
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}/members/{user.AccountId}", administrator, 204);
        await CallAsync(HttpMethod.Get, "/ready", before, 401);
        var after = await LoginWithPasswordAsync(email, password);
        await CallAsync(HttpMethod.Get, "/ready", after, 200);
        await CallAsync(HttpMethod.Get, OrganizationsPath, after, 200);
        await CallAsync(HttpMethod.Post, OrganizationsPath, after, 403, new OrganizationCreate("Company", "TIN-1"));
        await CallAsync(HttpMethod.Get, UsersPath, after, 403);
        await CallAsync(HttpMethod.Get, AuditPath, after, 403);
        await CallAsync(HttpMethod.Get, StaffAuditPath, after, 403);
        var response = await CallAsync(HttpMethod.Get, StaffAuditPath, administrator, 200);
        var audits = (await response.Content.ReadFromJsonAsync<AuditLogView[]>(Ct))!;
        Assert.Contains(audits, item => item.Action == "role.assigned");
        Assert.All(audits, item => Assert.DoesNotContain(email, item.ChangesJson));
    }

    [Fact]
    public async Task DisablingOneMembershipLeavesTheOtherCompanyAndItsAuditHistoryAlone()
    {
        var manager = await AddMemberAsync(await RegisterAsync(_email, _password));
        await AddRoleAsync(manager, "Manager", Permissions.ManageUsers, Permissions.ReadAudit);
        var admin = await LoginAsync(membershipId: manager.Id);
        var email = Email();
        var user = await RegisterAsync(email, _password);
        var original = await AddMemberAsync(user);
        await AddRoleAsync(original, "Monitor", Permissions.ReadAudit);
        var originalSession = await MemberLoginAsync(email, original.Id);
        var created = await CallAsync(HttpMethod.Post, UsersPath, admin, 200, new ProvisionUserRequest(email, null));
        var attached = (await created.Content.ReadFromJsonAsync<CompanyUserView>(Ct))!;
        var session = await MemberLoginAsync(email, attached.MembershipId);
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{attached.MembershipId}/disable", admin, 204);
        await CallAsync(HttpMethod.Post, $"{UsersPath}/{attached.MembershipId}/disable", admin, 204);
        await CallAsync(HttpMethod.Get, AuditPath, session, 401);
        var other = await CallAsync(HttpMethod.Get, AuditPath, originalSession, 200);
        Assert.Empty((await other.Content.ReadFromJsonAsync<AuditLogView[]>(Ct))!);
        var response = await CallAsync(HttpMethod.Get, AuditPath, admin, 200);
        var audits = (await response.Content.ReadFromJsonAsync<AuditLogView[]>(Ct))!;
        Assert.Single(audits, item => item.Action == "user.disabled");
        var memberships = await GetAsync("memberships", originalSession, 200);
        Assert.Equal(original.Id, Assert.Single((await memberships.Content.ReadFromJsonAsync<Guid[]>(Ct))!));
    }

    [Fact]
    public async Task BackgroundWritersUseOnlyTheActiveJobScopeAndAuditsAreAppendOnly()
    {
        var local = Guid.NewGuid();
        var foreign = Guid.NewGuid();
        var runner = _site.Services.GetRequiredService<OrganizationJobRunner>();
        await runner.RunAsync(local, async (services, ct) =>
        {
            var audit = services.GetRequiredService<IAuditWriter>();
            var entry = new AuditEntry(local, null, "record.updated", "Record", Guid.NewGuid().ToString());
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                audit.WriteAsync(entry with { OrganizationId = foreign }, ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                audit.WriteAsync(entry with { OrganizationId = null }, ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                audit.WriteAsync(entry with { ActorUserId = Guid.NewGuid() }, ct));
            await audit.WriteAsync(entry, ct);
            var outbox = services.GetRequiredService<IOutboxWriter>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                outbox.EnqueueAsync(foreign, "record.updated", new { }, ct));
        }, Ct);

        await using var identity = _site.Open();
        await using var other = _site.OpenCompany(identity, foreign);
        Assert.False(await other.Set<CompanyAuditLog>().AnyAsync(Ct));
        Assert.False(await other.Set<OutboxMessage>().AnyAsync(Ct));
        await using var company = _site.OpenCompany(identity, local);
        var auditRow = await company.Set<CompanyAuditLog>().SingleAsync(Ct);
        company.Remove(auditRow);
        await Assert.ThrowsAsync<InvalidOperationException>(() => company.SaveChangesAsync(Ct));
        Assert.False(await identity.StaffAuditLogs.AnyAsync(Ct));
    }

    [Fact]
    public async Task OutboxRetriesFailuresWithoutRecordingExceptionDetailsOrStarvingNewMessages()
    {
        var org = Guid.NewGuid();
        var runner = _site.Services.GetRequiredService<OrganizationJobRunner>();
        await runner.RunAsync(org, async (services, ct) =>
        {
            var queue = services.GetRequiredService<OutboxService>();
            await queue.EnqueueAsync(org, "first", new { }, ct);
            Assert.Equal(0, await queue.DispatchPendingAsync((_, _) =>
                throw new IOException("Private diagnostic information"), 1, ct));

            await using var identity = _site.Open();
            await using var company = _site.OpenCompany(identity, org);
            var failed = await company.Set<OutboxMessage>().AsNoTracking().SingleAsync(ct);
            Assert.Equal("dispatch_failed", failed.LastError);
            Assert.Equal(1, failed.Attempts);

            await queue.EnqueueAsync("second", new { }, ct);
            var handled = new List<string>();
            Task Handle(OutboxMessage item, CancellationToken cancellation)
            {
                handled.Add(item.EventType);
                return Task.CompletedTask;
            }
            Assert.Equal(1, await queue.DispatchPendingAsync(Handle, 1, ct));
            Assert.Equal(1, await queue.DispatchPendingAsync(Handle, 1, ct));
            Assert.Equal(0, await queue.DispatchPendingAsync(Handle, 1, ct));
            Assert.Equal(["second", "first"], handled);
        }, Ct);
    }

    [Fact]
    public async Task InvalidFormatDoesNotConsumeTheFirstNumber()
    {
        var runner = _site.Services.GetRequiredService<OrganizationJobRunner>();
        await runner.RunAsync(Guid.NewGuid(), async (services, ct) =>
        {
            var numbers = services.GetRequiredService<INumberingService>();
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                numbers.NextFormattedAsync("record", "REC", 0, ct));
            Assert.Equal("REC-000001", await numbers.NextFormattedAsync("record", "REC", ct: ct));
        }, Ct);
    }

    [Fact]
    public async Task MembershipRequiresAnOrganizationAndCompetingUpdatesConflict()
    {
        var user = await RegisterAsync(_email, _password);
        var member = await AddMemberAsync(user);
        await using var first = _site.Open();
        await using var second = _site.Open();
        var row = await first.Grants.SingleAsync(Ct);
        var stale = await second.Grants.SingleAsync(Ct);
        row.Disable();
        stale.Disable();
        await first.SaveChangesAsync(Ct);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
        await LoginAsync(membershipId: member.Id, expected: 401);
        first.Grants.Add(new LoginGrant(user, Guid.NewGuid()));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => first.SaveChangesAsync(Ct));
        Assert.Contains("FK_Grants_Organizations", failure.InnerException!.Message);
    }

    [Fact]
    public async Task StaffRoleNoOpDoesNotGenerateAnAuditEventAndAuditEditsAreRejected()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var role = await CreateAsync(Staff, admin, new RoleDefinition("Observer", [Permissions.Health]));
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}", admin, 200, role);
        var logs = await CallAsync(HttpMethod.Get, StaffAuditPath, admin, 200);
        var records = await logs.Content.ReadFromJsonAsync<AuditLogView[]>(Ct);
        Assert.Equal("role.created", Assert.Single(records!, x => x.EntityId == role.Id.ToString()).Action);
        await using var db = _site.Open();
        var row = await db.StaffAuditLogs.SingleAsync(a => a.EntityId == role.Id.ToString(), Ct);
        db.Entry(row).Property(x => x.Action).CurrentValue = "other";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
    }
}
