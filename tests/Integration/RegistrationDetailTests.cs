using DafPms.Modules.Platform.Features;

namespace DafPms.Integration;

public sealed partial class SignInTests
{
    [Fact]
    public async Task ConfigurableFieldsAreValidatedVersionedAndSnapshotAtSubmission()
    {
        var staff = await SignInAsBootstrapAdminAsync();
        var email = Email();
        await RegisterAsync(email, _password);
        var applicant = await MemberLoginAsync(email);
        var rules = await ReadPage<FormRules>(Form, staff);
        var field = new RegistrationField(Guid.NewGuid(), new("Category", "ምድብ"), "select", true,
            [new("First", "አንድ"), new("Second", "ሁለት")]);
        var date = new RegistrationField(Guid.NewGuid(), new("Established", "የተመሠረተበት"), "date", false, null);
        await CallAsync(HttpMethod.Put, Form, staff, 400, rules with { CustomFields = [field, field] });
        await CallAsync(HttpMethod.Put, Form, staff, 400, rules with { CustomFields = [field with { Kind = "file" }] });
        await CallAsync(HttpMethod.Put, Form, staff, 400, rules with { CustomFields = [field with { Options = [] }] });
        await CallAsync(HttpMethod.Put, Form, staff, 204, rules with { CustomFields = [field, date] });
        var config = await ReadPage<FormRules>(Applications + "/form", applicant);
        Assert.Equal(field.Id, config.CustomFields![0].Id);
        var input = Application() with { FormVersion = config.Version };
        await CallAsync(HttpMethod.Post, Applications, applicant, 400, input);
        await CallAsync(HttpMethod.Post, Applications, applicant, 400, input with { Answers = new() { [field.Id] = "2" } });
        await CallAsync(HttpMethod.Post, Applications, applicant, 400, input with
            { Answers = new() { [field.Id] = "1", [Guid.NewGuid()] = "unknown" } });
        await CallAsync(HttpMethod.Post, Applications, applicant, 400, input with
            { Answers = new() { [field.Id] = "1", [date.Id] = "2027-02-29" } });
        input = input with { Answers = new() { [field.Id] = "1", [date.Id] = "2020-01-01" } };
        await CallAsync(HttpMethod.Post, Applications, applicant, 204, input);
        await CallAsync(HttpMethod.Put, Form, staff, 204, config with { CustomFields = [] });
        await CallAsync(HttpMethod.Post, Applications, applicant, 409, input with { Tin = Guid.NewGuid().ToString("N") });
        var record = Assert.Single(await ReadPage<ApplicationView[]>(Review, staff));
        Assert.Equal(field.Label, record.Answers[0].Label);
        Assert.Equal(field.Options![1], record.Answers[0].Choice);
        Assert.Equal("2020-01-01", record.Answers[1].Value);
        var other = Email();
        await RegisterAsync(other, _password);
        Assert.Empty(await ReadPage<ApplicationView[]>(Applications, await MemberLoginAsync(other)));
        var plan = await Publish(staff);
        await CallAsync(HttpMethod.Post, $"{Review}/{record.Id}/approve", staff, 204, new Decision(record.Version, plan.Id));
        var org = Assert.Single(await ReadPage<OrganizationView[]>(OrganizationsPath, staff));
        var path = $"{OrganizationsPath}/{org.Id}";
        var details = await ReadPage<OrganizationView>(path, staff);
        Assert.Equal(record.Id, details.Application!.Id);
        Assert.Equal(record.Answers, details.Application.Answers);
        Assert.Equal(plan.Id, details.Subscription!.PlanId);

        var staffEmail = Email();
        var readerId = await RegisterAsync(staffEmail, _password, staff: true);
        var role = await CreateAsync(Staff, staff, new RoleDefinition("Directory reader",
            [Permissions.ReadOrganizations, Permissions.ReadStaffAudit]));
        await CallAsync(HttpMethod.Put, $"{Staff}/{role.Id}/members/{readerId}", staff, 204);
        var reader = await MemberLoginAsync(staffEmail);
        var limited = await ReadPage<OrganizationView>(path, reader);
        Assert.Null(limited.Application);
        Assert.Null(limited.Subscription);
        var events = await ReadPage<AuditLogView[]>(StaffAuditPath, reader);
        Assert.All(events, item => Assert.Null(item.Actor));
        Assert.Null(events.Single(e => e.Action == "registration.submitted").Target);
        await CallAsync(HttpMethod.Get, path, applicant, 403);
        await CallAsync(HttpMethod.Get, $"{OrganizationsPath}/{Guid.NewGuid()}", staff, 404);
    }

    [Fact]
    public async Task RenamePropagatesToDirectorySessionsAndSubscriptionsAndKeepsOriginalApplication()
    {
        var admin = await SignInAsBootstrapAdminAsync();
        var email = Email();
        await RegisterAsync(email, _password);
        var actor = await MemberLoginAsync(email);
        var original = Application();
        await CallAsync(HttpMethod.Post, Applications, actor, 204, original);
        var entry = Assert.Single(await ReadPage<ApplicationView[]>(Review, admin));
        var plan = await Publish(admin);
        await CallAsync(HttpMethod.Post, $"{Review}/{entry.Id}/approve", admin, 204, new Decision(entry.Version, plan.Id));
        var member = Assert.Single((await ProfileAsync(actor)).Companies);
        var scoped = await MemberLoginAsync(email, member.MembershipId);
        var settings = await ReadPage<OrganizationSettingsView>(SettingsPath, scoped);
        var change = new OrganizationSettingsUpdate("Updated organization", "ETB", "en", "Africa/Addis_Ababa",
            settings.Version, settings.OrganizationVersion);
        await CallAsync(HttpMethod.Put, SettingsPath, scoped, 200, change);
        var saved = await ReadPage<OrganizationSettingsView>(SettingsPath, scoped);
        Assert.Equal(change.DisplayName, saved.LegalName);
        await CallAsync(HttpMethod.Put, SettingsPath, scoped, 409, change with { Version = saved.Version });
        Assert.Equal(change.DisplayName, (await ProfileAsync(scoped)).ActiveCompany!.Name);
        Assert.Equal(change.DisplayName, Assert.Single((await ProfileAsync(actor)).Companies).Name);
        Assert.Equal(change.DisplayName, Assert.Single(await ReadPage<OrganizationView[]>(OrganizationsPath, admin)).Name);
        Assert.Equal(change.DisplayName, Assert.Single(await ReadPage<SubscriptionView[]>(Subscriptions, admin)).Name);
        Assert.Equal(original.Name, Assert.Single(await ReadPage<ApplicationView[]>(Applications, actor)).Name);
        var log = Assert.Single(await ReadPage<AuditLogView[]>(AuditPath, scoped));
        Assert.Equal(email, log.Actor);
        Assert.Equal(change.DisplayName, log.Target);
        Assert.Equal("settings.updated", log.Action);
        Assert.Contains("before", log.ChangesJson);
        Assert.Contains("after", log.ChangesJson);
        Assert.DoesNotContain(email, log.ChangesJson);
        var platform = await ReadPage<AuditLogView[]>(StaffAuditPath, admin);
        Assert.Equal(_email, platform.Single(x => x.Action == "registration.approved").Actor);
        Assert.Equal(email, platform.Single(x => x.Action == "registration.submitted").Actor);
    }
}
