using System.Text.Json;

namespace TailorSpadi.Domain.Tenancy;

public sealed record BankAccount(Guid Id, string Bank, string Name, string Number, bool Active, bool Primary);

public sealed record SubscriptionPeriod(Guid Id, string Kind, PlanTerms Terms, DateTime Start, DateTime End,
    int Months = 0, decimal Price = 0, Guid? BasePeriod = null);

public sealed record SubscriptionReversal(Guid PaymentId, DateTime AtUtc, Guid Actor, string Reason);

public sealed record PlanSchedule(string PlanId, DateTime AtUtc, string? Reason);

public sealed class Subscription
{
    public Guid Revision { get; set; }
    public List<SubscriptionPeriod> Periods { get; init; } = [];
    public List<SubscriptionReversal> Reversals { get; init; } = [];
    public PlanSchedule? Schedule { get; set; }
    public Guid? PreviewActor { get; set; }
    public Guid? PreviewPayment { get; set; }
    public Guid? PreviewRestores { get; set; }
    public Guid? Pending { get; set; }
    public DateTime? GraceUntil { get; set; }
    public Guid? LastPeriod { get; set; }
    public int? ReminderDays { get; set; }

    public static Subscription Read(string? json) => json == null ? new() : JsonSerializer.Deserialize<Subscription>(json)!;

    public bool Valid(SubscriptionPeriod period) => !Reversals.Any(r => r.PaymentId == period.Id ||
        r.PaymentId == period.BasePeriod);

    public SubscriptionPeriod? Current(DateTime now)
    {
        var latest = Periods.Where(p => Valid(p) && p.Start <= now).OrderBy(p => p.Start).LastOrDefault();
        var current = latest?.End > now ? latest : null;
        if (current == null && GraceUntil > now)
        {
            return Periods.LastOrDefault(p => Valid(p) && p.End.AddDays(3) == GraceUntil && p.Months > 0);
        }
        return current;
    }

    public IEnumerable<SubscriptionPeriod> Upcoming(DateTime now) =>
        Periods.Where(p => Valid(p) && p.Start > now).OrderBy(p => p.Start);
}

public sealed class SubscriptionPayment : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public string Reference { get; init; } = "";
    public string BankJson { get; init; } = "";
    public string TermsJson { get; init; } = "";
    public string Kind { get; init; } = "";
    public int Months { get; init; }
    public decimal Amount { get; init; }
    public decimal Price { get; init; }
    public Guid? PreviousPeriod { get; init; }
    public DateTime SubmittedAtUtc { get; init; }
    public byte[]? Proof { get; init; }
    public string? ProofType { get; init; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ReviewedBy { get; set; }
    public string? Rejection { get; set; }
}
