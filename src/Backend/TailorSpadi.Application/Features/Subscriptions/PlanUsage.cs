using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Subscriptions;

public sealed record PlanUsage(int Styles, int Staff, int Learners, int Customers, int Orders, int Quotes, long StorageBytes)
{
    public const long Megabyte = 1024L * 1024;

    public static async Task<PlanTerms?> Current(IAppDbContext db, Guid tenant, DateTime now, CancellationToken ct)
    {
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct);
        if (catalog?.ActivatedAtUtc == null || catalog.ActivatedAtUtc > now)
        {
            return null;
        }
        var period = await db.Tenants.AsNoTracking().Where(t => t.Id == tenant)
            .Select(t => new { t.PlanSnapshotJson, t.PlanEndsAtUtc, Subscription = t.PlanEndsAtUtc <= now ? t.SubscriptionJson : null }).SingleAsync(ct);
        return catalog.Effective(period.PlanSnapshotJson, period.PlanEndsAtUtc, now, period.Subscription);
    }

    public static async Task<PlanUsage> Read(IAppDbContext db, Guid tenant, BusinessTime time, DateTime now, CancellationToken ct)
    {
        var local = time.ToLocalTime(now);
        var month = new DateOnly(local.Year, local.Month, 1);
        var start = time.GetUtcDayBounds(month).Start;
        var end = time.GetUtcDayBounds(month.AddMonths(1)).Start;
        var jobs = db.StaffEmployments.IgnoreQueryFilters().Where(job => job.TenantId == tenant);
        var members = db.TenantMemberships.IgnoreQueryFilters().Where(m => m.TenantId == tenant);
        var active = await (from job in jobs
                            join member in members on job.UserId equals member.UserId
                            where member.Role == TenantRole.TenantStaff && member.IsActive &&
                                job.EndedAtUtc == null && job.OfferExpiresAtUtc == null
                            select job.EmploymentType).ToListAsync(ct);
        int learners = active.Count(type => type == "Apprentice");
        int customers = await members.CountAsync(m => m.Role == TenantRole.Customer || m.WasCustomer, ct)
            + await db.WalkInCustomers.IgnoreQueryFilters().CountAsync(c => c.TenantId == tenant, ct);
        int styles = await db.CatalogStyles.IgnoreQueryFilters().CountAsync(s => s.TenantId == tenant && s.PublishedJson != null, ct);
        var orders = db.Orders.IgnoreQueryFilters().Where(o => o.TenantId == tenant);
        var designs = db.DesignRequests.IgnoreQueryFilters().Where(d => d.TenantId == tenant);
        int accepted = await orders.CountAsync(o => o.ReviewedAtUtc >= start && o.ReviewedAtUtc < end && o.DeclineReason == null, ct);
        int quoted = await designs.CountAsync(d => d.FirstQuotedAtUtc >= start && d.FirstQuotedAtUtc < end, ct);
        long bytes = await StorageAsync(db, tenant, ct);
        return new(styles, active.Count - learners, learners, customers, accepted, quoted, bytes);
    }

    public static async Task<long> StorageAsync(IAppDbContext db, Guid? tenant, CancellationToken ct) =>
        await db.Tenants.Where(t => tenant == null || t.Id == tenant).SumAsync(t => t.LogoBytes, ct)
        + await db.CatalogImages.IgnoreQueryFilters().Where(i => tenant == null || i.TenantId == tenant).SumAsync(i => i.Bytes, ct)
        + await db.Orders.IgnoreQueryFilters().Where(o => tenant == null || o.TenantId == tenant).SumAsync(o => o.PhotoBytes, ct)
        + await db.DesignRequests.IgnoreQueryFilters().Where(d => d.OrderId == null && (tenant == null || d.TenantId == tenant)).SumAsync(d => d.PhotoBytes, ct);

    public static long ImageBytes(params string?[] records)
    {
        long bytes = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            if (record?.Contains("data:image/", StringComparison.Ordinal) == true)
            {
                using var json = JsonDocument.Parse(record);
                Count(json.RootElement);
            }
        }
        return bytes;

        void Count(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Array:
                    foreach (var item in value.EnumerateArray())
                    {
                        Count(item);
                    }
                    break;
                case JsonValueKind.Object:
                    foreach (var item in value.EnumerateObject())
                    {
                        Count(item.Value);
                    }
                    break;
                case JsonValueKind.String:
                    var text = value.GetString()!;
                    int offset = text.IndexOf(";base64,", StringComparison.Ordinal);
                    if (offset > 0 && seen.Add(text) && text.StartsWith("data:image/", StringComparison.Ordinal))
                    {
                        int padding = text.EndsWith("==", StringComparison.Ordinal) ? 2 : text.EndsWith('=') ? 1 : 0;
                        bytes += Math.Max(0, (text.Length - offset - 8) / 4 * 3 - padding);
                    }
                    break;
            }
        }
    }

    public static ProblemException Limit(string resource) => ProblemException.Conflict("plan_limit",
        $"The business has reached its {resource} allowance. Reduce usage or check upgrade options.");

    public static void Require(PlanTerms? terms, string feature)
    {
        if (terms != null && !terms.Has(feature))
        {
            throw ProblemException.Forbidden("plan_feature", "This feature is unavailable on your plan. Review upgrade options.");
        }
    }

    public static string[] Allowed(string[] permissions, PlanTerms? terms) => terms == null ? permissions :
        permissions.Where(action => action switch
        {
            "ViewOperations" or "ViewFinancialReports" => terms.Has("Reports"),
            "AssignWork" or "ViewAssignedWork" => terms.Has("Assignments") && terms.Has("Production"),
            "ViewStaff" or "EditStaff" => terms.Has("Staff") || terms.Has("Learners"),
            "ViewWorkshop" => terms.Has("Production"),
            "SuperviseLearners" => terms.Has("Learners"),
            "InviteStaff" => terms.Has("Staff") || terms.Has("Learners"),
            "ManageCatalog" or "ViewStyles" => terms.Has("Catalog"),
            "ManageQuotes" => terms.Has("Quotations"),
            "RecordMeasurements" => terms.Has("Measurements"),
            "EditCustomers" => terms.Has("Customers"),
            "CreateWalkIns" or "ReviewRequests" => terms.Has("Orders"),
            "RecordPayments" or "CorrectPayments" or "PrintReceipts" or "ViewBalances" => terms.Has("ManualPayments"),
            "ManageProduction" or "UpdateCutting" or "UpdateSewing" or "UpdateFinishing"
                or "ManageFittings" or "ManageAssignedFittings" or "QualityChecks" => terms.Has("Production"),
            "ViewDashboard" => terms.Has("Dashboard"),
            _ => true
        }).ToArray();

    public static int Warning(long used, long limit, int previous, bool monthly)
    {
        decimal percent = limit > 0 ? 100m * used / limit : 0;
        if (!monthly && percent < 75)
        {
            return 0;
        }
        int reached = percent >= 100 ? 100 : percent >= 90 ? 90 : percent >= 80 ? 80 : 0;
        return Math.Max(previous, reached);
    }

    public static Notification Notice(Guid shop, Guid owner, string message, DateTime now) => new()
    {
        TenantId = shop, RecipientId = owner, Management = true, CreatedAtUtc = now,
        EventKey = "plan-" + Guid.NewGuid().ToString("N"), Message = message, Path = "/backoffice/subscription"
    };
}
