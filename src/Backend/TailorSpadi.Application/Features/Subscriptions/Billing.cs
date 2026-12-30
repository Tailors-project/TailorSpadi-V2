using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Subscriptions;

public sealed record BillingAction(string Action, Guid Revision, int CatalogRevision, string? PlanId = null,
    int Months = 0, Guid? BankId = null, string? Reference = null, byte[]? Proof = null, decimal? Amount = null,
    Guid? PaymentId = null, string? Reason = null, int Days = 0);
public sealed record BankChange(int Revision, BankAccount Account);
public sealed record Offer(string Kind, string PlanId, int Months, decimal Amount, decimal Price);

public sealed class Billing(IAppDbContext db, ICurrentUser user, CommerceAccess access, PlanManagement plans,
    SubscriptionLifecycle lifecycle, IImageProcessor images, BusinessTime time, TimeProvider clock, Tenants.PlatformPolicy policy)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static ProblemException Invalid(string text) => ProblemException.BadRequest("billing_input", text);
    private static ProblemException Changed() => ProblemException.Conflict("billing_changed", "Subscription details changed. Refresh and review before continuing.");

    private Guid Owner()
    {
        if (user.Role != TenantRole.TenantOwner || user.Scope != AuthScope.Tenant)
        {
            throw ProblemException.Forbidden("billing_owner", "Only the business owner can change the subscription.");
        }
        return access.Require(StaffPermission.ViewSubscription);
    }

    public async Task<object> Directory(string? search, int? page, CancellationToken ct)
    {
        bool super = await plans.RequireAdministrator(ct);
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PlanCatalog();
        var query = db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim().ToLowerInvariant();
            query = query.Where(t => t.BusinessName.ToLower().Contains(term) || t.Subdomain!.Contains(term));
        }
        var rows = await query.Select(t => new { t.Id, t.BusinessName, t.Subdomain,
                Pending = db.SubscriptionPayments.IgnoreQueryFilters().Any(p => p.TenantId == t.Id && p.ReviewedAtUtc == null) })
            .OrderByDescending(t => t.Pending).ThenBy(t => t.BusinessName).ThenBy(t => t.Id)
            .Skip(Math.Clamp(page ?? 0, 0, 1000000) * 25).Take(26).ToListAsync(ct);
        return new { super, catalog.Revision, Accounts = super ? catalog.Accounts() : [], Shops = rows.Take(25), More = rows.Count > 25 };
    }

    public async Task SaveBank(BankChange input, CancellationToken ct)
    {
        await using var tx = await db.LockAdministratorsAsync(ct);
        await plans.RequireAdministrator(ct, true);
        var catalog = await db.PlanCatalogs.SingleOrDefaultAsync(ct);
        if (catalog == null)
        {
            catalog = new PlanCatalog();
            db.PlanCatalogs.Add(catalog);
        }
        if (input.Revision != catalog.Revision)
        {
            throw Changed();
        }
        var item = input.Account;
        if (item == null || string.IsNullOrWhiteSpace(item.Bank) || string.IsNullOrWhiteSpace(item.Name) ||
            item.Bank.Length > 100 || item.Name.Length > 120 || item.Number is not { Length: >= 1 and <= 34 } ||
            !item.Number.All(char.IsAsciiDigit) || item.Primary && !item.Active)
        {
            throw Invalid("Enter bank and account names and a numeric account number. The primary account must be active.");
        }
        var accounts = catalog.Accounts().ToList();
        if (item.Id != Guid.Empty && !accounts.Any(a => a.Id == item.Id))
        {
            throw Changed();
        }
        var before = accounts.SingleOrDefault(a => a.Id == item.Id);
        item = item with { Id = before?.Id ?? Guid.NewGuid(), Bank = item.Bank.Trim(), Name = item.Name.Trim() };
        accounts.RemoveAll(a => a.Id == item.Id);
        if (accounts.Any(a => a.Bank.Equals(item.Bank, StringComparison.OrdinalIgnoreCase) && a.Number == item.Number))
        {
            throw Invalid("That bank account already exists.");
        }
        if (item.Primary)
        {
            accounts = accounts.Select(a => a with { Primary = false }).ToList();
        }
        accounts.Add(item);
        if (accounts.Any(a => a.Active) && !accounts.Any(a => a.Primary))
        {
            int first = accounts.FindIndex(a => a.Active);
            accounts[first] = accounts[first] with { Primary = true };
        }
        foreach (var existing in catalog.Accounts().Where(a => a.Id != item.Id))
        {
            var updated = accounts.Single(a => a.Id == existing.Id);
            if (updated.Primary != existing.Primary)
            {
                db.Audit(clock, "admin.bank-primary", user.Id, null, recordId: updated.Id,
                    previousValue: BankLabel(existing), newValue: BankLabel(updated));
            }
        }
        catalog.AccountsJson = JsonSerializer.Serialize(accounts);
        catalog.Revision++;
        db.Audit(clock, before == null ? "admin.bank-add" : "admin.bank-edit", user.Id, null,
            recordId: item.Id, previousValue: before == null ? null : BankLabel(before), newValue: BankLabel(accounts.Single(a => a.Id == item.Id)));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        static string BankLabel(BankAccount account)
        {
            var status = account.Primary ? "Primary" : account.Active ? "Active" : "Inactive";
            string ending = account.Number[Math.Max(0, account.Number.Length - 4)..];
            return $"{account.Bank} ending {ending} / {status}";
        }
    }

    private IEnumerable<Offer> Offers(PlanCatalog catalog, Subscription state, DateTime now)
    {
        var active = state.Current(now);
        if (state.Pending != null || !catalog.Accounts().Any(a => a.Active))
        {
            yield break;
        }
        bool paid = active?.Months > 0;
        bool renewal = paid || state.Upcoming(now).Any();
        foreach (var plan in catalog.Plans().Where(p => p.Id != "free"))
        {
            foreach (var price in plan.Prices.Where(p => p.Enabled))
            {
                if (state.Schedule == null || state.Schedule.PlanId == plan.Id)
                {
                    yield return new(renewal ? "Renewal" : "Purchase", plan.Id, price.Months, price.Amount, price.Amount);
                }
                if (paid && active != null && active.Terms.Id != plan.Id && active.Months == price.Months &&
                    price.Amount > active.Price && state.Schedule == null)
                {
                    var today = time.ToLocalTime(now).Date;
                    var basis = state.Periods.SingleOrDefault(p => p.Id == active.BasePeriod) ?? active;
                    int total = (time.ToLocalTime(active.End).Date - time.ToLocalTime(basis.Start).Date).Days;
                    int left = (time.ToLocalTime(active.End).Date - today).Days;
                    if (total > 0 && left > 0)
                    {
                        decimal amount = decimal.Round((price.Amount - active.Price) / total * left, 2, MidpointRounding.AwayFromZero);
                        if (amount > 0)
                        {
                            yield return new("Upgrade", plan.Id, price.Months, amount, price.Amount);
                        }
                    }
                }
            }
        }
    }

    public async Task<object> Read(Guid? business, CancellationToken ct)
    {
        bool admin = business.HasValue;
        if (admin)
        {
            await plans.RequireAdministrator(ct);
        }
        Guid id = business ?? access.Require(StaffPermission.ViewSubscription);
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct);
        if (catalog?.ActivatedAtUtc == null || catalog.ActivatedAtUtc > Now)
        {
            return new { active = false };
        }
        var shop = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw Invalid("Unknown business.");
        var state = Subscription.Read(shop.SubscriptionJson);
        var now = Now;
        var current = state.Current(now);
        var history = await db.SubscriptionPayments.IgnoreQueryFilters().Where(p => p.TenantId == id)
            .OrderByDescending(p => p.SubmittedAtUtc).Select(p => new { p.Id, p.Reference, p.Kind, p.Amount, p.Months,
                p.TermsJson, p.BankJson, p.SubmittedAtUtc, p.ReviewedAtUtc, p.Rejection, HasProof = p.ProofType != null }).ToListAsync(ct);
        bool owner = !admin && user.Role == TenantRole.TenantOwner;
        return new
        {
            active = true, owner, policy.Settings.PaymentInstructions, state.Revision, CatalogRevision = catalog.Revision, current, state.Schedule,
            state.Pending, GraceUntil = current?.End.AddDays(3) == state.GraceUntil ? state.GraceUntil : null,
            Upcoming = state.Upcoming(now), shop.BusinessName,
            Days = current == null ? 0 : Math.Max(0, (int)Math.Ceiling((current.End - now).TotalDays)),
            TrialAvailable = current == null && !state.Upcoming(now).Any() && !state.Periods.Any(p => p.Kind == "Trial") && state.Pending == null,
            Accounts = owner ? catalog.Accounts().Where(a => a.Active).OrderByDescending(a => a.Primary).ToArray() : [],
            Offers = owner ? Offers(catalog, state, now).ToArray() : [],
            History = history.Select(p => new { p.Id, p.Reference, p.Kind, p.Amount, p.Months, p.SubmittedAtUtc,
                p.ReviewedAtUtc, p.Rejection, p.HasProof, Plan = JsonSerializer.Deserialize<PlanTerms>(p.TermsJson)!.Name,
                Bank = JsonSerializer.Deserialize<BankAccount>(p.BankJson), Reversal = state.Reversals.SingleOrDefault(r => r.PaymentId == p.Id) })
        };
    }

    public async Task<object> Proof(Guid payment, CancellationToken ct)
    {
        await plans.RequireAdministrator(ct);
        return await db.SubscriptionPayments.IgnoreQueryFilters().Where(p => p.Id == payment && p.ProofType != null)
            .Select(p => new { p.Proof, p.ProofType }).SingleOrDefaultAsync(ct) ?? throw Invalid("Proof unavailable.");
    }

    public async Task<object> Change(Guid? business, BillingAction input, CancellationToken ct)
    {
        bool admin = business.HasValue;
        Guid id = business ?? Owner();
        if (admin)
        {
            await plans.RequireAdministrator(ct, input.Action is "preview" or "reverse");
        }
        if (await db.Tenants.AnyAsync(t => t.Id == id && t.SubscriptionDueUtc <= Now, ct))
        {
            await lifecycle.ProcessDue(ct);
        }
        await using var tx = await db.LockAdministratorsAsync(ct);
        if (admin)
        {
            await plans.RequireAdministrator(ct, input.Action is "preview" or "reverse");
        }
        var now = Now;
        var catalog = await db.PlanCatalogs.SingleOrDefaultAsync(ct);
        if (catalog?.ActivatedAtUtc == null || catalog.ActivatedAtUtc > now || catalog.Revision != input.CatalogRevision)
        {
            throw Changed();
        }
        var shop = await db.Tenants.SingleOrDefaultAsync(t => t.Id == id && t.Status == TenantStatus.Active, ct)
            ?? throw Invalid("Choose an active business.");
        var state = Subscription.Read(shop.SubscriptionJson);
        if (state.Revision != input.Revision || shop.SubscriptionDueUtc <= now)
        {
            throw Changed();
        }
        var active = state.Current(now);
        string reason = input.Reason?.Trim() ?? "";
        if (reason.Length > 200 || reason.Length == 0 && input.Action is "reject" or "reverse" or "extend")
        {
            throw Invalid("Enter a reason of up to 200 characters.");
        }

        var (record, message, preview) = admin
            ? await Review(id, state, input, reason, now, ct)
            : await OwnerAction(id, catalog, state, input, reason, now, ct);
        if (preview == null)
        {
            state.PreviewPayment = null;
            state.PreviewActor = null;
            state.PreviewRestores = null;
            lifecycle.Notify(shop, message, now);
        }
        lifecycle.Store(shop, state, now);
        db.Audit(clock, "subscription." + input.Action, user.Id, id, reason, record, active?.Terms.Name,
            input.Action == "schedule" ? state.Schedule?.PlanId : state.Current(now)?.Terms.Name ?? "Free");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { state.Revision, preview, message };
    }

    private async Task<(Guid? Record, string Message, object? Preview)> Review(Guid id, Subscription state,
        BillingAction input, string reason, DateTime now, CancellationToken ct)
    {
        var active = state.Current(now);
        Guid? record;
        string message;
        object? preview = null;
        if (input.Action == "extend" && active?.Kind == "Trial" && input.Days is > 0 and <= 3650)
        {
            var end = active.End.AddDays(input.Days);
            state.Periods[state.Periods.IndexOf(active)] = active with { End = end };
            state.ReminderDays = null;
            record = active.Id;
            message = $"Your trial was extended by {input.Days} days to {end:dd MMM yyyy}.";
        }
        else
        {
            var payment = await db.SubscriptionPayments.IgnoreQueryFilters()
                .SingleOrDefaultAsync(p => p.TenantId == id && p.Id == input.PaymentId, ct) ?? throw Invalid("Select a payment.");
            record = payment.Id;
            if (input.Action is "preview" or "reverse")
            {
                (message, preview) = Reverse(state, payment, input.Action, reason, now);
            }
            else
            {
                if (state.Pending != payment.Id || payment.ReviewedAtUtc != null || input.Action is not ("approve" or "reject"))
                {
                    throw Changed();
                }
                message = input.Action == "approve" ? Approve(state, payment, now) : $"Subscription payment rejected. {reason}";
                payment.ReviewedAtUtc = now;
                payment.ReviewedBy = user.Id;
                payment.Rejection = input.Action == "reject" ? reason : null;
                state.GraceUntil = null;
                state.Pending = null;
            }
        }
        return (record, message, preview);
    }

    private (string Message, object? Preview) Reverse(Subscription state, SubscriptionPayment payment,
        string action, string reason, DateTime now)
    {
        static string Label(SubscriptionPeriod? p) => p == null ? "Free" : $"{p.Terms.Name} ({p.Kind})";
        var active = state.Current(now);
        if (payment.ReviewedAtUtc == null || payment.Rejection != null ||
            state.Reversals.Any(r => r.PaymentId == payment.Id))
        {
            throw Changed();
        }
        var reversal = new SubscriptionReversal(payment.Id, now, user.Id!.Value, reason);
        state.Reversals.Add(reversal);
        var restore = state.Current(now);
        if (action == "preview")
        {
            var preview = new { Previous = Label(active), Restored = Label(restore),
                Ends = restore?.End, Upcoming = state.Upcoming(now).Select(p => p.Terms.Name).ToArray() };
            state.Reversals.Remove(reversal);
            state.PreviewActor = user.Id;
            state.PreviewPayment = payment.Id;
            state.PreviewRestores = restore?.Id;
            return ("", preview);
        }
        if (state.PreviewActor != user.Id || state.PreviewPayment != payment.Id || state.PreviewRestores != restore?.Id)
        {
            throw Invalid("Preview the effect on access before confirming the reversal.");
        }
        if (restore == null)
        {
            state.GraceUntil = null;
            state.Schedule = null;
        }
        return ($"A subscription payment was reversed. Your current plan is {restore?.Terms.Name ?? "Free"}. {reason}", null);
    }

    private async Task<(Guid? Record, string Message, object? Preview)> OwnerAction(Guid id, PlanCatalog catalog,
        Subscription state, BillingAction input, string reason, DateTime now, CancellationToken ct)
    {
        var active = state.Current(now);
        Guid? record = null;
        string message;
        switch (input.Action)
        {
            case "trial" when active == null && state.Pending == null && !state.Upcoming(now).Any() && !state.Periods.Any(p => p.Kind == "Trial"):
                var trial = catalog.Plans().Single(p => p.Id == catalog.TrialPlanId);
                record = Guid.NewGuid();
                state.Periods.Add(new(record.Value, "Trial", trial, now, now.AddDays(catalog.TrialDays)));
                message = $"Your {catalog.TrialDays}-day {trial.Name} trial has started.";
                break;
            case "schedule" when active?.Months > 0 && state.Pending == null && !state.Upcoming(now).Any():
                var target = catalog.Plans().SingleOrDefault(p => p.Id == input.PlanId && p.Id != active.Terms.Id)
                    ?? throw Invalid("Select a different plan.");
                if (target.Id != "free" && (!target.Prices.Any(p => p.Enabled) || !catalog.Accounts().Any(a => a.Active)))
                {
                    throw Invalid("The selected paid plan is not available for renewal.");
                }
                state.Schedule = new(target.Id, active.End, reason);
                message = $"Your change to {target.Name} is scheduled for {active.End:dd MMM yyyy}." +
                    (target.Id == "free" ? "" : " A paid plan requires manual payment approval.");
                break;
            case "withdraw" when state.Schedule != null && state.Pending == null:
                state.Schedule = null;
                message = "Your scheduled subscription change was withdrawn.";
                break;
            case "Purchase" or "Renewal" or "Upgrade":
                var payment = await Submit(id, catalog, state, input, now, ct);
                record = payment.Id;
                state.Pending = payment.Id;
                if (payment.Kind == "Renewal" && active != null)
                {
                    state.GraceUntil = (state.Upcoming(now).LastOrDefault() ?? active).End.AddDays(3);
                }
                message = "Payment verification pending. Your transfer will be reviewed by TailorSpadi.";
                break;
            default:
                throw Invalid("This subscription action is unavailable. Refresh and review your plan.");
        }
        return (record, message, null);
    }

    private async Task<SubscriptionPayment> Submit(Guid id, PlanCatalog catalog, Subscription state, BillingAction input,
        DateTime now, CancellationToken ct)
    {
        var offer = Offers(catalog, state, now).SingleOrDefault(o => o.PlanId == input.PlanId &&
            o.Months == input.Months && o.Kind == input.Action && o.Amount == input.Amount) ?? throw Changed();
        var bank = catalog.Accounts().SingleOrDefault(a => a.Id == input.BankId && a.Active)
            ?? throw Invalid("Choose an active bank account.");
        string reference = input.Reference?.Trim().ToUpperInvariant() ?? "";
        if (reference.Length is < 1 or > 120 || reference.Any(char.IsControl))
        {
            throw Invalid("Enter the transfer reference of up to 120 characters.");
        }
        if (await db.SubscriptionPayments.IgnoreQueryFilters().AnyAsync(p => p.Reference == reference && p.Rejection == null, ct))
        {
            throw Invalid("This transfer reference is already recorded.");
        }
        ProcessedImage? proof = null;
        if (input.Proof != null)
        {
            try
            {
                if (input.Proof.Length > 2 * 1024 * 1024)
                {
                    throw new InvalidImageException("Too large.");
                }
                proof = images.ProcessGarmentPhoto(input.Proof);
            }
            catch (InvalidImageException)
            {
                throw Invalid("Choose a valid PNG, JPEG or WebP receipt up to 2 MB.");
            }
        }
        var payment = new SubscriptionPayment
        {
            TenantId = id, SubmittedAtUtc = now, Reference = reference, BankJson = JsonSerializer.Serialize(bank),
            TermsJson = JsonSerializer.Serialize(catalog.Plans().Single(p => p.Id == input.PlanId)),
            Months = offer.Months, Price = offer.Price, Amount = offer.Amount, Kind = offer.Kind,
            PreviousPeriod = state.Current(now)?.Id, Proof = proof?.Content, ProofType = proof?.ContentType
        };
        db.SubscriptionPayments.Add(payment);
        return payment;
    }

    private string Approve(Subscription state, SubscriptionPayment payment, DateTime now)
    {
        var plan = JsonSerializer.Deserialize<PlanTerms>(payment.TermsJson)!;
        var previous = state.Periods.SingleOrDefault(p => p.Id == payment.PreviousPeriod && state.Valid(p));
        DateTime start = now;
        DateTime end;
        Guid? basis = null;
        if (payment.Kind == "Upgrade")
        {
            if (previous == null || previous.End <= now || state.Current(now)?.Id != previous.Id)
            {
                throw Invalid("The upgrade period has ended or changed. Reject the submission and resolve the transfer manually.");
            }
            basis = previous.BasePeriod ?? previous.Id;
            end = previous.End;
        }
        else
        {
            // A reversal may leave a gap before a protected prepaid period.
            var last = state.Upcoming(now).LastOrDefault() ?? state.Current(now);
            if (last?.Months > 0)
            {
                start = last.End;
            }
            end = lifecycle.PeriodEnd(start, payment.Months);
        }
        state.Periods.Add(new(payment.Id, payment.Kind, plan, start, end, payment.Months, payment.Price, basis));
        state.Schedule = null;
        return $"Payment approved. {plan.Name} runs from {start:dd MMM yyyy} to {end:dd MMM yyyy}.";
    }
}
