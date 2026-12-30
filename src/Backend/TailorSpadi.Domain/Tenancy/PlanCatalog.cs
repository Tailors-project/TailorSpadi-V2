using System.Text.Json;

namespace TailorSpadi.Domain.Tenancy;

public sealed record PlanLimits(int? Styles, int? Photos, int? Staff, int? Learners, int? Orders, int? Quotes,
    int? StorageMb, int? Customers = null);

public sealed record PlanPrice(int Months, decimal Amount, bool Enabled);

public sealed record PlanTerms(string Id, string Name, PlanLimits Limits, string[] Features, PlanPrice[] Prices, bool Custom = false)
{
    public static readonly string[] Core = ["Website", "Catalog", "Customers", "Measurements", "Orders",
        "ManualPayments", "Quotations", "Production", "Dashboard"];
    public static readonly string[] Team = ["Staff", "Learners", "Assignments", "Reports"];
    public static readonly string[] All = [.. Core, .. Team, "CustomRoles", "Overrides"];

    public bool Has(string feature) => Features.Contains(feature);

    public static PlanTerms[] Defaults() =>
    [
        new("free", "Free", new(10, 3, 0, 0, 20, 5, 100), Core, []),
        new("starter", "Starter", new(50, 5, 2, 2, 100, 50, 500), [.. Core, .. Team], []),
        new("professional", "Professional", new(200, 8, 10, 10, 500, 200, 2048), All, []),
        new("enterprise", "Enterprise", new(null, null, null, null, null, null, null), All, [], true)
    ];
}

public sealed class PlanCatalog
{
    public int Id { get; init; } = 1;
    public int Revision { get; set; }
    public string PlansJson { get; set; } = JsonSerializer.Serialize(PlanTerms.Defaults());
    public string SettingsJson { get; set; } = "{}";
    public string AccountsJson { get; set; } = "[]";
    public BankAccount[] Accounts() => JsonSerializer.Deserialize<BankAccount[]>(AccountsJson)!;
    public int TrialDays { get; set; } = 30;
    public string TrialPlanId { get; set; } = "starter";
    public DateTime? ActivatedAtUtc { get; set; }

    public PlanTerms[] Plans() => JsonSerializer.Deserialize<PlanTerms[]>(PlansJson)!;

    public PlanTerms? Effective(string? snapshot, DateTime? end, DateTime now, string? subscription = null)
    {
        if (!ActivatedAtUtc.HasValue || ActivatedAtUtc > now)
        {
            return null;
        }
        if (snapshot != null && end > now)
        {
            return JsonSerializer.Deserialize<PlanTerms>(snapshot)!;
        }
        // A prepaid period can start between two passes of the reminder worker.
        return Subscription.Read(subscription).Current(now)?.Terms ?? Plans().Single(plan => plan.Id == "free");
    }
}
