using System.Data;
using System.Text.Json;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using DafPms.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed partial class OnboardingStore(IdentityDatabase db, CompanyDatabases companies,
    ICurrentContext current, TimeProvider clock) : IOnboardingStore
{
    private Guid Actor => current.UserId ?? throw new InvalidOperationException();

    public async Task<FormRules> FormAsync(CancellationToken ct)
    {
        var form = await db.RegistrationForms.AsNoTracking().SingleOrDefaultAsync(ct) ?? new RegistrationForm();
        return FormRules.From(form, Read<RegistrationField>(form.CustomFieldsJson));
    }

    internal static T[] Read<T>(string? json) => json is null ? [] : JsonSerializer.Deserialize<T[]>(json)!;

    public Task<OnboardingError> ConfigureAsync(FormRules input, CancellationToken ct) => WriteAsync(async () =>
    {
        var form = await db.RegistrationForms.SingleOrDefaultAsync(ct);
        if (form is null)
        {
            form = new RegistrationForm();
            db.RegistrationForms.Add(form);
        }
        if (!form.Version.SequenceEqual(input.Version)) return OnboardingError.Conflict;
        form.Configure(input.Representative, input.Phone, input.Address, input.License, input.Website,
            JsonSerializer.Serialize(input.CustomFields ?? []));
        Audit("registration.configured", "RegistrationForm", "1", new()
        {
            ["customFieldCount"] = input.CustomFields?.Length ?? 0,
            ["representative"] = input.Representative, ["contactMode"] = input.Phone, ["locationMode"] = input.Address,
            ["license"] = input.License, ["website"] = input.Website
        });
        return OnboardingError.None;
    }, ct);

    public Task<OnboardingError> SubmitAsync(ApplicationInput input, CancellationToken ct) => WriteAsync(async () =>
    {
        if (!await VerifiedAsync(Actor, ct)) return OnboardingError.Unverified;
        var form = await FormAsync(ct);
        if ((input.FormVersion is not null || form.CustomFields is { Length: > 0 }) &&
            !form.Version.SequenceEqual(input.FormVersion ?? [])) return OnboardingError.Conflict;
        if (!form.Accepts(input) || !RegistrationField.TryCapture(form.CustomFields ?? [], input.Answers ?? [], out var answers))
            return OnboardingError.Invalid;
        var normalized = input.Tin.ToUpperInvariant();
        if (await db.Organizations.AnyAsync(o => o.NormalizedTin == normalized, ct)) return OnboardingError.Conflict;
        var entry = Registration.Submit(Actor, input.Name, input.Tin, input.Representative, input.Phone,
            input.Address, input.License, input.Website, clock.GetUtcNow(), JsonSerializer.Serialize(answers));
        db.Registrations.Add(entry);
        Audit("registration.submitted", "Registration", entry.Id.ToString());
        return OnboardingError.None;
    }, ct);

    private Task<bool> VerifiedAsync(Guid id, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id == id && u.EmailConfirmed && !u.Disabled && !u.IsPlatformStaff &&
            !u.MustChangePassword, ct);

    public async Task<ApplicationView[]> ApplicationsAsync(Guid? submitter, int page, CancellationToken ct)
    {
        var today = Organization.Today(clock.GetUtcNow());
        var rows = await (
            from r in db.Registrations.AsNoTracking()
            join u in db.Users on r.SubmitterId equals u.Id
            join o in db.Organizations on r.ApprovedOrganizationId equals o.Id into orgs
            from org in orgs.DefaultIfEmpty()
            join p in db.Plans on org.PlanId equals p.Id into plans
            from plan in plans.DefaultIfEmpty()
            where !submitter.HasValue || r.SubmitterId == submitter
            orderby r.State == RegistrationState.Pending descending, r.VerifiedAtSubmission descending, r.Id
            select new { Entry = r, u.Email, Org = org, Plan = plan.Name }
        ).Skip((page - 1) * 50).Take(50).ToArrayAsync(ct);
        return rows.Select(row => Application(row.Entry, row.Email!, row.Org, row.Plan, today)).ToArray();
    }

    internal static ApplicationView Application(Registration r, string email, Organization? org, string? plan, DateOnly today) =>
        new(r.Id, r.Name, r.Tin, email, r.Representative, r.Phone, r.Address, r.License, r.Website,
            r.State.ToString(), r.VerifiedAtSubmission, r.DecidedAt, r.Reason, r.Version,
            org?.SubscriptionStatus(today), plan, org?.RenewalDate, Read<RegistrationAnswer>(r.AnswersJson));

    public Task<OnboardingError> DecideAsync(Guid id, Decision input, CancellationToken ct) => WriteAsync(async () =>
    {
        var entry = await db.Registrations
            .FromSql($"SELECT * FROM [platform].[Registrations] WITH (UPDLOCK) WHERE [Id] = {id}")
            .SingleOrDefaultAsync(ct);
        if (entry is null) return OnboardingError.Missing;
        if (entry.State != RegistrationState.Pending || !entry.Version.SequenceEqual(input.Version))
            return OnboardingError.Conflict;
        if (entry.SubmitterId == Actor) return OnboardingError.Forbidden;
        var now = clock.GetUtcNow();
        if (input.PlanId is not { } planId)
        {
            entry.Reject(Actor, input.Reason!, now);
            Audit("registration.rejected", "Registration", id.ToString());
            return OnboardingError.None;
        }
        if (!await VerifiedAsync(entry.SubmitterId, ct)) return OnboardingError.Unverified;
        var plan = await db.Plans.SingleOrDefaultAsync(p => p.Id == planId && p.Available, ct);
        if (plan is null) return OnboardingError.Invalid;

        var org = Organization.Create(entry.Name, entry.Tin, now);
        org.AssignPlan(plan, Organization.Today(now).AddDays(plan.TermDays), now);
        var member = new LoginGrant(entry.SubmitterId, org.Id);
        entry.Approve(Actor, org, now);
        db.AddRange(org, member);
        Audit("registration.approved", "Registration", id.ToString(),
            new() { ["organizationId"] = org.Id, ["planId"] = plan.Id, ["planName"] = plan.Name, ["renewal"] = org.RenewalDate });
        await db.SaveChangesAsync(ct);

        // The new scope is derived solely from the approved application, on the same SQL transaction.
        await using var company = companies.Open(new RoleScope(org.Id));
        var admin = new CompanyRole();
        admin.Define("Organization administrator", Permissions.Company.ToArray());
        var assignment = new CompanyAssignment();
        assignment.Assign(admin.Id, member.Id);
        company.AddRange(admin, assignment);
        await company.SaveChangesAsync(ct);
        return OnboardingError.None;
    }, ct);

    private void Audit(string action, string type, string id, Dictionary<string, object?>? details = null) =>
        db.StaffAuditLogs.Add(StaffAuditLog.Record(Actor, action, type, id, details, clock.GetUtcNow()));

    private async Task<OnboardingError> WriteAsync(Func<Task<OnboardingError>> action, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var outer = tx is null ? db.Database.CurrentTransaction : null;
        if (outer is not null) await outer.CreateSavepointAsync("Onboarding", ct);
        try
        {
            var error = await action();
            if (error != OnboardingError.None) return error;
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return OnboardingError.None;
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException ||
            (ex as SqlException ?? ex.InnerException as SqlException)?.Number is 2601 or 2627 or 1205)
        {
            if (outer is not null) await outer.RollbackToSavepointAsync("Onboarding", ct);
            db.ChangeTracker.Clear();
            return OnboardingError.Conflict;
        }
    }
}
