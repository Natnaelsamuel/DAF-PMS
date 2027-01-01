namespace DafPms.Modules.Platform.Domain;

// Published terms are immutable. Retiring a plan only stops new assignments.
internal sealed class SubscriptionPlan
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = "";
    public string NormalizedName { get; private set; } = "";
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "ETB";
    public int TermDays { get; private set; }
    public int MaxUsers { get; private set; }
    public bool Available { get; private set; } = true;
    public byte[] Version { get; private set; } = null!;

    public static SubscriptionPlan Publish(string name, decimal price, int termDays, int maxUsers) =>
        new() { Name = name, NormalizedName = name.ToUpperInvariant(), Price = price,
            TermDays = termDays, MaxUsers = maxUsers };

    public void SetAvailability(bool available) => Available = available;
}

internal sealed partial class Organization
{
    public const int GraceDays = 7;
    public Guid? PlanId { get; private set; }
    public DateOnly? RenewalDate { get; private set; }
    public bool Suspended { get; private set; }
    public bool PlanRequired { get; private set; } = true;

    public static DateOnly Today(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, "Africa/Addis_Ababa").DateTime);

    public string SubscriptionStatus(DateOnly today) =>
        Suspended ? "Suspended" : RenewalDate is not { } due ? (PlanRequired ? "Unassigned" : "Legacy") :
        today < due ? "Active" : today.AddDays(-GraceDays) < due ? "Grace" : "Suspended";

    public void AssignPlan(SubscriptionPlan plan, DateOnly renewal, DateTimeOffset now)
    {
        if (!plan.Available && PlanId != plan.Id)
        {
            throw new InvalidOperationException("Plan retired.");
        }
        PlanRequired = true;
        PlanId = plan.Id;
        RenewalDate = renewal;
        UpdatedAt = now;
    }

    public void Suspend(DateTimeOffset now)
    {
        Suspended = true;
        UpdatedAt = now;
    }

    public void Restore(DateTimeOffset now)
    {
        Suspended = false;
        UpdatedAt = now;
    }
}
