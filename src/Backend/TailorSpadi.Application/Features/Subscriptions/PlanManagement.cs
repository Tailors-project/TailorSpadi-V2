using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Subscriptions;

public sealed record PlanChange(int Revision, PlanTerms? Plan, string? TrialPlanId = null, int? TrialDays = null,
    bool ApplyIncreases = false);

public sealed class PlanManagement(IAppDbContext db, ICurrentUser user, CommerceAccess access, BusinessTime time, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task RequireAdministrator(CancellationToken ct)
    {
        if (user.Scope != AuthScope.Admin || !await db.Users.AnyAsync(u => u.Id == user.Id && u.IsPlatformAdmin &&
                u.IsActive && (u.AdminRole == AdminRole.Super || u.AdminRole == AdminRole.Subscription), ct))
        {
            throw ProblemException.Forbidden("plan_admin", "Subscription administrator access is required.");
        }
    }

    private static object View(PlanCatalog catalog) => new
    {
        catalog.Revision, catalog.TrialDays, catalog.TrialPlanId, catalog.ActivatedAtUtc,
        Plans = catalog.Plans(), Features = PlanTerms.All
    };

    public async Task<object> Read(CancellationToken ct)
    {
        await RequireAdministrator(ct);
        return View(await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PlanCatalog());
    }

    public async Task<object> Business(CancellationToken ct)
    {
        var shop = access.Require(StaffPermission.ViewSubscription);
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PlanCatalog();
        var now = Now;
        var period = await db.Tenants.AsNoTracking().Where(t => t.Id == shop)
            .Select(t => new { t.PlanSnapshotJson, t.PlanEndsAtUtc }).SingleAsync(ct);
        var current = catalog.Effective(period.PlanSnapshotJson, period.PlanEndsAtUtc, now);
        var usage = await PlanUsage.Read(db, shop, time, now, ct);
        var local = time.ToLocalTime(now);
        static PlanTerms Visible(PlanTerms plan) => plan with { Prices = plan.Prices.Where(price => price.Enabled).ToArray() };
        return new { Current = current == null ? null : Visible(current), usage, Plans = catalog.Plans().Select(Visible),
            catalog.TrialPlanId, catalog.TrialDays,
            Resets = new DateOnly(local.Year, local.Month, 1).AddMonths(1), Owner = user.Role == TenantRole.TenantOwner };
    }

    public async Task<object> Change(PlanChange input, CancellationToken ct)
    {
        await using var transaction = await db.LockAdministratorsAsync(ct);
        await RequireAdministrator(ct);
        var catalog = await db.PlanCatalogs.SingleOrDefaultAsync(ct);
        if (catalog == null)
        {
            catalog = new PlanCatalog();
            db.PlanCatalogs.Add(catalog);
        }
        if (input.Revision != catalog.Revision)
        {
            throw ProblemException.Conflict("plans_changed", "Plans changed. Refresh before saving.");
        }
        var plans = catalog.Plans();
        if (input.Plan is { } plan)
        {
            bool create = string.IsNullOrEmpty(plan.Id);
            var previous = plans.SingleOrDefault(p => p.Id == plan.Id);
            if (!create && (previous == null || previous.Custom != plan.Custom))
            {
                throw Invalid("Select an existing plan.");
            }
            plan = Validate(plan, plans);
            if (create)
            {
                plan = plan with { Id = Guid.NewGuid().ToString("N") };
                plans = [.. plans, plan];
            }
            else
            {
                plans = plans.Select(p => p.Id == plan.Id ? plan : p).ToArray();
            }
            catalog.PlansJson = JsonSerializer.Serialize(plans);
            if (previous != null && catalog.ActivatedAtUtc <= Now)
            {
                await NotifySubscribers(plan, input.ApplyIncreases, ct);
            }
            db.Audit(clock, create ? "admin.plan-create" : "admin.plan-update", user.Id, null,
                plan.Id + (input.ApplyIncreases ? " · immediate increases" : ""), newValue: plan.Name, previousValue: previous?.Name);
        }
        else
        {
            if (input.TrialDays is not (>= 1 and <= 3650) || !plans.Any(p => p.Id == input.TrialPlanId && p.Id != "free"))
            {
                throw Invalid("Select a paid trial plan and a positive duration of up to 3,650 days.");
            }
            db.Audit(clock, "admin.trial-settings", user.Id, null, previousValue: $"{catalog.TrialPlanId} {catalog.TrialDays}",
                newValue: $"{input.TrialPlanId} {input.TrialDays}");
            catalog.TrialPlanId = input.TrialPlanId!;
            catalog.TrialDays = input.TrialDays.Value;
        }
        catalog.Revision++;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return View(catalog);
    }

    private static ProblemException Invalid(string message) => ProblemException.BadRequest("plan_input", message);

    private static PlanTerms Validate(PlanTerms plan, PlanTerms[] plans)
    {
        if (string.IsNullOrWhiteSpace(plan.Name) || plan.Name.Length > 60 ||
            plans.Any(p => p.Id != plan.Id && p.Name.Equals(plan.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw Invalid("Choose a unique plan name of up to 60 characters.");
        }
        if (plan.Limits is not { } l || l.Staff < 0 || l.Learners < 0 || l.Orders < 0 || l.Quotes < 0 ||
            l.Styles < 0 || l.Photos < 0 || l.StorageMb < 0 || l.Customers < 0)
        {
            throw Invalid("Use zero, a positive number or unlimited for each allowance.");
        }
        if (plan.Features == null || plan.Features.Except(PlanTerms.All).Any() ||
            plan.Id == "free" && (plan.Features.Contains("Staff") || plan.Features.Contains("Learners")))
        {
            throw Invalid("Choose valid features. The Free plan is for the owner alone.");
        }
        if (plan.Prices == null || plan.Id == "free" && plan.Prices.Length != 0 ||
            plan.Prices.Any(p => p == null || p.Months is < 1 or > 1200 ||
                !plan.Custom && p.Months is not (1 or 3 or 6 or 12) || p.Amount <= 0 || decimal.Round(p.Amount, 2) != p.Amount)
            || plan.Prices.Select(p => p.Months).Distinct().Count() != plan.Prices.Length)
        {
            throw Invalid("Enter a positive naira price for each distinct billing period. Free has no paid periods.");
        }
        return plan with { Name = plan.Name.Trim(), Features = plan.Features.Distinct().ToArray() };
    }

    private async Task NotifySubscribers(PlanTerms plan, bool apply, CancellationToken ct)
    {
        var now = Now;
        var shops = await db.Tenants.Where(s => s.Status == TenantStatus.Active).ToListAsync(ct);
        foreach (var shop in shops)
        {
            var saved = shop.PlanSnapshotJson != null && shop.PlanEndsAtUtc > now
                ? JsonSerializer.Deserialize<PlanTerms>(shop.PlanSnapshotJson) : null;
            if ((saved?.Id ?? "free") != plan.Id)
            {
                continue;
            }
            if (apply && saved != null)
            {
                shop.PlanSnapshotJson = JsonSerializer.Serialize(saved with { Limits = Increase(saved.Limits, plan.Limits) });
                shop.Touch(now);
            }
            var message = saved == null ? "Free plan settings have changed. Existing records are preserved."
                : "Plan settings have changed. Paid terms are protected through the purchased period. Review the next renewal.";
            db.Notifications.Add(PlanUsage.Notice(shop.Id, shop.CreatedByUserId, message, now));
        }
    }

    internal static PlanLimits Increase(PlanLimits old, PlanLimits next)
    {
        static int? Higher(int? a, int? b) => a == null || b == null ? null : Math.Max(a.Value, b.Value);
        return new(Higher(old.Styles, next.Styles), Higher(old.Photos, next.Photos), Higher(old.Staff, next.Staff),
            Higher(old.Learners, next.Learners), Higher(old.Orders, next.Orders), Higher(old.Quotes, next.Quotes),
            Higher(old.StorageMb, next.StorageMb), Higher(old.Customers, next.Customers));
    }
}
