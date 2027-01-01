using DafPms.Modules.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Modules.Platform.Data;

internal static class OnboardingModel
{
    public static void Configure(ModelBuilder model)
    {
        var plan = model.Entity<SubscriptionPlan>();
        plan.ToTable("SubscriptionPlans", t => t.HasCheckConstraint("CK_PlanTerms",
            "[Price] >= 0 AND [TermDays] BETWEEN 1 AND 3650 AND [MaxUsers] > 0 AND [Currency] = 'ETB'"));
        plan.Property(x => x.Name).HasMaxLength(100);
        plan.Property(x => x.NormalizedName).HasMaxLength(100);
        plan.HasIndex(x => x.NormalizedName).IsUnique().HasFilter("[Available] = 1");
        plan.Property(x => x.Price).HasPrecision(18, 2);
        plan.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
        plan.Property(x => x.Version).IsRowVersion();

        // The platform directory owns one current subscription per organization.
        var org = model.Entity<Organization>();
        org.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        org.ToTable("Organizations", t => t.HasCheckConstraint("CK_SubscriptionDates",
            "([PlanId] IS NULL AND [RenewalDate] IS NULL) OR ([PlanId] IS NOT NULL AND [RenewalDate] IS NOT NULL)"));

        var form = model.Entity<RegistrationForm>();
        form.ToTable("RegistrationForms", t => t.HasCheckConstraint("CK_RegistrationForm", "[Id] = 1"));
        form.Property(x => x.Id).ValueGeneratedNever();
        foreach (var field in new[] { "Representative", "Phone", "Address", "License", "Website" })
        {
            form.Property<string>(field).HasMaxLength(8);
        }
        form.Property(x => x.Version).IsRowVersion();

        var entry = model.Entity<Registration>();
        entry.ToTable("Registrations", t => t.HasCheckConstraint("CK_RegistrationDecision",
            "([State] = 0 AND [ReviewerId] IS NULL AND [DecidedAt] IS NULL AND [ApprovedOrganizationId] IS NULL AND [Reason] IS NULL)" +
            " OR ([ReviewerId] IS NOT NULL AND [ReviewerId] <> [SubmitterId] AND [DecidedAt] IS NOT NULL AND " +
            "(([State] = 1 AND [ApprovedOrganizationId] IS NOT NULL AND [Reason] IS NULL)" +
            " OR ([State] = 2 AND [ApprovedOrganizationId] IS NULL AND [Reason] IS NOT NULL)))"));
        entry.Property(x => x.Name).HasMaxLength(200);
        entry.Property(x => x.Tin).HasMaxLength(64);
        entry.Property(x => x.NormalizedTin).HasMaxLength(64);
        entry.Property(x => x.Representative).HasMaxLength(120);
        entry.Property(x => x.Phone).HasMaxLength(30);
        entry.Property(x => x.Address).HasMaxLength(300);
        entry.Property(x => x.License).HasMaxLength(100);
        entry.Property(x => x.Website).HasMaxLength(250);
        entry.Property(x => x.Reason).HasMaxLength(500);
        entry.Property(x => x.Version).IsRowVersion();
        entry.HasIndex(x => x.NormalizedTin).IsUnique().HasFilter("[State] = 0");
        entry.HasIndex(x => x.ApprovedOrganizationId).IsUnique().HasFilter("[ApprovedOrganizationId] IS NOT NULL");
        entry.HasIndex(x => new { x.SubmitterId, x.VerifiedAtSubmission });
        entry.HasIndex(x => new { x.State, x.VerifiedAtSubmission });
        entry.HasOne<Account>().WithMany().HasForeignKey(x => x.SubmitterId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Account>().WithMany().HasForeignKey(x => x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Organization>().WithMany().HasForeignKey(x => x.ApprovedOrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
