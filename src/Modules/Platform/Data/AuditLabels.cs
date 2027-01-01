using System.Text.Json;
using DafPms.Modules.Platform.Domain;
using DafPms.Modules.Platform.Features;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal sealed partial class AuditStore
{
    // Resolve current labels at read time. Persist only IDs for people and never read outside the caller's scope.
    private async Task<AuditLogView[]> DescribeAsync(AuditLogView[] rows, CompanyRolesDatabase? company,
        CancellationToken ct)
    {
        if (rows.Length == 0) return rows;
        var keys = rows.Select(r => new
        {
            Row = r, Id = Guid.TryParse(r.EntityId, out var id) ? id : Guid.Empty, Member = MemberId(r)
        }).ToArray();
        var actors = rows.Select(r => r.ActorUserId ?? Guid.Empty).Distinct().ToArray();
        var targets = keys.SelectMany(k => new[] { k.Id, k.Member }).Distinct().ToArray();
        var names = new Dictionary<(string, Guid), string>();
        var people = new Dictionary<Guid, string>();
        void Add(string type, Dictionary<Guid, string> values)
        {
            foreach (var (id, label) in values) names[(type, id)] = label;
        }

        if (company is not null)
        {
            if (current.Permissions.Contains(Permissions.ReadUsers))
            {
                var members = await (from g in identity.Grants
                    join u in identity.Users on g.AccountId equals u.Id
                    where g.OrganizationId == current.OrganizationId && !u.IsPlatformStaff &&
                        (actors.Contains(u.Id) || targets.Contains(g.Id))
                    select new { g.Id, g.AccountId, u.Email }).ToListAsync(ct);
                foreach (var m in members)
                {
                    people[m.AccountId] = m.Email!;
                    names[("LoginGrant", m.Id)] = m.Email!;
                }
            }
            if (current.Permissions.Contains(Permissions.ReadRoles))
                Add("CompanyRole", await company.Set<CompanyRole>().Where(r => targets.Contains(r.Id))
                    .ToDictionaryAsync(r => r.Id, r => r.Name, ct));
            Add("OrganizationSettings", await identity.Organizations.Where(o => o.Id == current.OrganizationId)
                .ToDictionaryAsync(o => o.Id, o => o.Name, ct));
        }
        else
        {
            if (current.Permissions.Contains(Permissions.ReadStaffUsers))
            {
                people = await identity.Users.Where(u => u.IsPlatformStaff &&
                        (actors.Contains(u.Id) || targets.Contains(u.Id)))
                    .ToDictionaryAsync(u => u.Id, u => u.Email!, ct);
                Add("Account", people);
            }
            if (current.Permissions.Contains(Permissions.ReviewRegistrations))
            {
                var entries = await (from r in identity.Registrations
                    join u in identity.Users on r.SubmitterId equals u.Id
                    where targets.Contains(r.Id)
                    select new { r.Id, r.Name, r.SubmitterId, u.Email }).ToListAsync(ct);
                foreach (var e in entries)
                {
                    names[("Registration", e.Id)] = e.Name;
                    people[e.SubmitterId] = e.Email!;
                }
            }
            if (current.Permissions.Contains(Permissions.ReadStaffRoles))
                Add("StaffRole", await identity.Set<StaffRole>().Where(r => targets.Contains(r.Id))
                    .ToDictionaryAsync(r => r.Id, r => r.Name, ct));
            if (current.Permissions.Contains(Permissions.ReadOrganizations) ||
                current.Permissions.Contains(Permissions.ManageSubscriptions))
                Add("Organization", await identity.Organizations.Where(o => targets.Contains(o.Id))
                    .ToDictionaryAsync(o => o.Id, o => o.Name, ct));
            if (current.Permissions.Contains(Permissions.ManagePlans))
                Add("SubscriptionPlan", await identity.Plans.Where(p => targets.Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id, p => p.Name, ct));
        }

        return keys.Select(k => k.Row with
        {
            Actor = people.GetValueOrDefault(k.Row.ActorUserId ?? Guid.Empty),
            Target = names.GetValueOrDefault((k.Row.EntityType, k.Id)),
            Member = names.GetValueOrDefault((company is null ? "Account" : "LoginGrant", k.Member))
        }).ToArray();
    }

    private static Guid MemberId(AuditLogView row)
    {
        if (row.Action is not ("role.assigned" or "role.revoked")) return Guid.Empty;
        using var json = JsonDocument.Parse(row.ChangesJson);
        return json.RootElement.TryGetProperty("memberId", out var value) && value.ValueKind == JsonValueKind.String
            && value.TryGetGuid(out var id) ? id : Guid.Empty;
    }
}
