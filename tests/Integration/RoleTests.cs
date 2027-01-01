using System.Net.Http.Json;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    private const string Roles = "/api/v1/roles";
    private const string Staff = "/api/v1/staff-roles";

    [Fact]
    public async Task CompanyPermissionsCombineOnlyWithinTheCurrentMembership()
    {
        var owner = await RegisterAsync(_email, _password);
        var first = await AddMemberAsync(owner);
        var second = await AddMemberAsync(owner);
        var reader = await AddRoleAsync(first, "Reader", Permissions.ReadRoles);
        var editor = await AddRoleAsync(first, "Editor", Permissions.ManageRoles);
        await AddRoleAsync(second, "Reader", Permissions.ReadRoles);
        var one = await LoginAsync(membershipId: first.Id);
        var two = await LoginAsync(membershipId: second.Id);
        var unscoped = await LoginAsync();
        await CallAsync(HttpMethod.Get, Roles, null, 401);
        await CallAsync(HttpMethod.Get, Roles, unscoped, 403);
        await CallAsync(HttpMethod.Get, Staff, one, 403);
        await CallAsync(HttpMethod.Get, Roles + "?page=0", one, 400);

        var definition = new RoleDefinition("New role", [Permissions.ReadRoles]);
        await CallAsync(HttpMethod.Post, Roles, two, 403, definition);
        await CallAsync(HttpMethod.Post, Roles, one, 200, definition);
        await CallAsync(HttpMethod.Post, Roles, one, 409, definition with { Name = " new ROLE " });
        var listed = await ListAsync(one);
        Assert.Equal(["Editor", "New role", "Reader"], listed.Select(x => x.Name));
        var only = Assert.Single(await ListAsync(two));
        Assert.NotEqual(reader.Id, only.Id);
        await CallAsync(HttpMethod.Put, $"{Roles}/{only.Id}", one, 404, only);
        await CallAsync(HttpMethod.Put, $"{Roles}/{Guid.NewGuid()}", one, 404, only);
        await CallAsync(HttpMethod.Put, $"{Roles}/{editor.Id}", one, 403, editor);
    }

    [Fact]
    public async Task EditorsCannotDelegateMissingPermissionsOrAlterTheirOwnAssignments()
    {
        var actor = await AddMemberAsync(await RegisterAsync(_email, _password));
        var other = await AddMemberAsync(await RegisterAsync(Email(), Password()), actor.OrganizationId);
        var foreign = await AddMemberAsync(other.AccountId);
        var editor = await AddRoleAsync(actor, "Editor", Permissions.ManageRoles, Permissions.AssignRoles);
        var stronger = await AddRoleAsync(other, "Reader", Permissions.ReadRoles);
        var token = await LoginAsync(membershipId: actor.Id);
        var invalid = new RoleDefinition("Invalid", [Permissions.Health]);
        await CallAsync(HttpMethod.Post, Roles, token, 400, invalid);
        await CallAsync(HttpMethod.Post, Roles, token, 400, invalid with { Permissions = ["unknown.role.code"] });
        await CallAsync(HttpMethod.Post, Roles, token, 400, invalid with { Name = " ", Permissions = [] });
        await CallAsync(HttpMethod.Post, Roles, token, 403, invalid with { Permissions = [Permissions.ReadRoles] });
        await CallAsync(HttpMethod.Put, $"{Roles}/{stronger.Id}", token, 403, stronger with { Permissions = [] });
        await CallAsync(HttpMethod.Put, MemberPath(stronger, other), token, 403);
        await CallAsync(HttpMethod.Put, MemberPath(editor, actor), token, 403);
        await CallAsync(HttpMethod.Delete, MemberPath(editor, actor), token, 403);
        await CallAsync(HttpMethod.Put, MemberPath(editor, foreign), token, 404);
        await CallAsync(HttpMethod.Put, $"{Roles}/{editor.Id}/members/{Guid.NewGuid()}", token, 404);
    }

    [Fact]
    public async Task AssignmentEditAndRemovalRevokeAccessAndRefreshAndRejectStaleVersions()
    {
        var actor = await AddMemberAsync(await RegisterAsync(_email, _password));
        await AddRoleAsync(actor, "Manager", Permissions.Company.ToArray());
        var email = Email();
        var member = await AddMemberAsync(await RegisterAsync(email, _password), actor.OrganizationId);
        var manager = await LoginAsync(membershipId: actor.Id);
        var before = await MemberLoginAsync(email, member.Id);
        await CallAsync(HttpMethod.Get, Roles, before, 403);
        var role = await CreateAsync(Roles, manager, new RoleDefinition("Reader", [Permissions.ReadRoles]));
        var path = MemberPath(role, member);
        await CallAsync(HttpMethod.Put, path, manager, 204);
        await HealthAsync(before, 401);
        await PostAsync("refresh", new { before.RefreshToken }, 401);
        var granted = await MemberLoginAsync(email, member.Id);
        await CallAsync(HttpMethod.Put, path, manager, 204);
        await CallAsync(HttpMethod.Put, $"{Roles}/{role.Id}", manager, 200, role);
        await CallAsync(HttpMethod.Get, Roles, granted, 200);

        var update = role with { Name = "Revised", Permissions = [Permissions.ReadRoles, Permissions.ManageRoles] };
        await CallAsync(HttpMethod.Put, $"{Roles}/{role.Id}", manager, 200, update);
        await CallAsync(HttpMethod.Put, $"{Roles}/{role.Id}", manager, 409, role);
        await CallAsync(HttpMethod.Get, Roles, granted, 401);
        await PostAsync("refresh", new { granted.RefreshToken }, 401);
        var revised = await MemberLoginAsync(email, member.Id);
        await CallAsync(HttpMethod.Get, Roles, revised, 200);
        await CallAsync(HttpMethod.Delete, path, manager, 204);
        await CallAsync(HttpMethod.Get, Roles, revised, 401);
        await CallAsync(HttpMethod.Get, Roles, await MemberLoginAsync(email, member.Id), 403);
    }

    [Fact]
    public async Task OnlyAuthorizedStaffManagePlatformRolesWithoutCompanyAccess()
    {
        Assert.True(await BootstrapAsync(_email, _password));
        await PostAsync("verify-email", new { email = _email, code = _site.Code }, 204);
        var temporary = await LoginAsync();
        await CallAsync(HttpMethod.Get, Staff, temporary, 403);
        var next = Password();
        await PostAsync("change-password", new { currentPassword = _password, newPassword = next }, 204, temporary);
        var admin = await LoginAsync(password: next);
        await CallAsync(HttpMethod.Get, Roles, admin, 403);
        await CallAsync(HttpMethod.Post, Staff, admin, 400, new RoleDefinition("Invalid", [Permissions.ReadRoles]));
        var options = await CallAsync(HttpMethod.Get, Staff + "/permissions", admin, 200);
        Assert.Equal(Permissions.Staff.Order(), (await options.Content.ReadFromJsonAsync<string[]>(Ct))!);
        var email = Email();
        var staffId = await RegisterAsync(email, _password, staff: true);
        var inconsistentGrant = await AddMemberAsync(staffId);
        await PostAsync("login", new { email, password = _password, membershipId = inconsistentGrant.Id }, 401);
        var ordinary = await RegisterAsync(Email(), Password());
        var staff = await MemberLoginAsync(email);
        await CallAsync(HttpMethod.Get, Staff, staff, 403);
        await HealthAsync(staff, 403);
        var role = await CreateAsync(Staff, admin, new RoleDefinition("Monitor", [Permissions.Health]));
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}/members/{ordinary}", admin, 404);
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}/members/{staffId}", admin, 204);
        await HealthAsync(staff, 401);
        var monitor = await MemberLoginAsync(email);
        await HealthAsync(monitor, 200);
        await CallAsync(HttpMethod.Get, Roles, monitor, 403);
        await CallAsync(HttpMethod.Post, Staff, monitor, 403, new RoleDefinition("Other", []));
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}", admin, 200, role with { Permissions = [] });
        await HealthAsync(monitor, 401);
        await HealthAsync(await MemberLoginAsync(email), 403);
    }

    [Fact]
    public async Task SqlRejectsAssignmentsAcrossCompaniesEvenWhenBypassingTheFeature()
    {
        var account = await RegisterAsync(_email, _password);
        var first = await AddMemberAsync(account);
        var second = await AddMemberAsync(account);
        var role = await AddRoleAsync(first, "Reader", Permissions.ReadRoles);
        await using var identity = _site.Open();
        await using var company = _site.OpenCompany(identity, first.OrganizationId);
        var mismatched = new CompanyAssignment();
        mismatched.Assign(role.Id, second.Id);
        company.Add(mismatched);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => company.SaveChangesAsync(Ct));
        Assert.Contains("FK_CompanyRoleAssignments_Grants", failure.InnerException!.Message);
    }

    private static string MemberPath(RoleView role, LoginGrant member) => $"{Roles}/{role.Id}/members/{member.Id}";

    private async Task<Credentials> MemberLoginAsync(string email, Guid? membershipId = null) =>
        await ReadAsync(await PostAsync("login", new { email, password = _password, membershipId }, 200));

    private async Task<LoginGrant> AddMemberAsync(Guid account, Guid? organization = null)
    {
        await using var identity = _site.Open();
        if (organization is null)
        {
            var company = Organization.Create("Fixture", Guid.NewGuid().ToString("N"), _site.Clock.GetUtcNow());
            var plan = SubscriptionPlan.Publish(Guid.NewGuid().ToString("N"), 100m, 365, 100);
            identity.Plans.Add(plan);
            company.AssignPlan(plan, Organization.Today(_site.Clock.GetUtcNow()).AddDays(plan.TermDays), _site.Clock.GetUtcNow());
            identity.Organizations.Add(company);
            organization = company.Id;
        }
        var grant = new LoginGrant(account, organization.Value);
        identity.Add(grant);
        await identity.SaveChangesAsync(Ct);
        return grant;
    }

    private async Task<RoleView> AddRoleAsync(LoginGrant member, string name, params string[] codes)
    {
        await using var identity = _site.Open();
        await using var db = _site.OpenCompany(identity, member.OrganizationId);
        var role = new CompanyRole();
        role.Define(name, codes);
        var link = new CompanyAssignment();
        link.Assign(role.Id, member.Id);
        db.AddRange(role, link);
        await db.SaveChangesAsync(Ct);
        return RoleView.From(role);
    }

    private async Task<RoleView[]> ListAsync(Credentials token) =>
        (await (await CallAsync(HttpMethod.Get, Roles, token, 200)).Content.ReadFromJsonAsync<RoleView[]>(Ct))!;

    private async Task<RoleView> CreateAsync(string path, Credentials token, RoleDefinition definition) =>
        (await (await CallAsync(HttpMethod.Post, path, token, 200, definition)).Content
            .ReadFromJsonAsync<RoleView>(Ct))!;

    private Task<HttpResponseMessage> CallAsync(HttpMethod method, string path, Credentials? token, int status,
        object? body = null) => SendAsync(new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body)
        }, token, status);
}
