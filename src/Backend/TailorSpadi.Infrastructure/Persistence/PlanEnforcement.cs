using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence;

// Evaluate the original and proposed records together, including writes from personal accounts.
internal static class PlanEnforcement
{
    public static Guid[] Prepare(AppDbContext db)
    {
        var shops = new HashSet<Guid>();
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            switch (entry.Entity)
            {
                case Tenant shop when entry.Property(nameof(Tenant.LogoBytes)).IsModified ||
                    entry.Property(nameof(Tenant.PlanSnapshotJson)).IsModified || entry.Property(nameof(Tenant.PlanEndsAtUtc)).IsModified:
                    shops.Add(shop.Id);
                    break;
                case ShopOrder order:
                    order.PhotoBytes = PlanUsage.ImageBytes(order.ItemsJson, order.ChangesJson, order.PreparationJson, order.WorkJson);
                    shops.Add(order.TenantId);
                    break;
                case DesignRequest design:
                    design.PhotoBytes = PlanUsage.ImageBytes(design.DesignJson);
                    shops.Add(design.TenantId);
                    break;
                case CatalogStyle or CatalogImage or StaffEmployment or TenantMembership or WalkInCustomer:
                    shops.Add(((ITenantOwned)entry.Entity).TenantId);
                    break;
            }
        }
        return shops.Order().ToArray();
    }

    public static async Task Check(AppDbContext db, Guid shop, BusinessTime time, DateTime now, CancellationToken ct)
    {
        // Hold the shop lock through commit so two simultaneous acceptances cannot spend the last slot.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({shop.ToString()}, 9))", ct);
        var changed = db.ChangeTracker.Entries<Tenant>().SingleOrDefault(e => e.Entity.Id == shop &&
            (e.Property(t => t.PlanSnapshotJson).IsModified || e.Property(t => t.PlanEndsAtUtc).IsModified));
        var plan = changed == null ? await PlanUsage.Current(db, shop, now, ct)
            : (await db.PlanCatalogs.SingleAsync(ct)).Effective(changed.Entity.PlanSnapshotJson, changed.Entity.PlanEndsAtUtc, now);
        if (changed != null && plan?.Id == "free")
        {
            await StaffMemberships.SuspendForFreePlanAsync(db, shop, now, ct);
        }
        if (plan == null)
        {
            return;
        }
        var limit = plan.Limits;
        var usage = await PlanUsage.Read(db, shop, time, now, ct);
        IEnumerable<EntityEntry<T>> Changes<T>() where T : class, ITenantOwned =>
            db.ChangeTracker.Entries<T>().Where(e => e.Entity.TenantId == shop && e.State != EntityState.Unchanged);

        static void CheckLimit(int added, int used, int? maximum, string name)
        {
            if (added > 0 && used + added > maximum)
            {
                throw PlanUsage.Limit(name);
            }
        }

        var designs = Changes<DesignRequest>().ToArray();
        int first = designs.Count(e => e.Entity.FirstQuotedAtUtc != null &&
            (e.State == EntityState.Added || e.Property(d => d.FirstQuotedAtUtc).OriginalValue == null));
        var orders = Changes<ShopOrder>().ToArray();
        var accepted = orders.Where(e => e.Entity.Status == OrderStatus.Accepted &&
            (e.State == EntityState.Added || e.Property(o => o.ReviewedAtUtc).OriginalValue == null)).ToArray();
        int ordinary = accepted.Count(e => !designs.Any(d => d.Entity.OrderId == e.Entity.Id && d.State == EntityState.Modified));
        if (first > 0)
        {
            PlanUsage.Require(plan, "Quotations");
            CheckLimit(first, usage.Quotes, limit.Quotes, "monthly quotation");
        }
        if (orders.Any(e => e.State == EntityState.Added && e.Entity.Status == OrderStatus.Pending)
            && (!plan.Has("Website") || !plan.Has("Orders")))
        {
            throw Application.Common.ProblemException.Conflict("unavailable", "This shop is not taking new orders.");
        }
        if (ordinary > 0 || first > 0)
        {
            PlanUsage.Require(plan, "Orders");
            CheckLimit(Math.Max(ordinary, 1), usage.Orders, limit.Orders, "monthly order");
        }
        int published = 0;
        static int Photos(string? json) => string.IsNullOrEmpty(json) ? 0 :
            JsonSerializer.Deserialize<StyleDetails>(json)?.Photos?.Length ?? 0;
        foreach (var entry in Changes<CatalogStyle>().Where(e => e.State != EntityState.Deleted))
        {
            var style = entry.Entity;
            var live = entry.State == EntityState.Added ? null : entry.Property(s => s.PublishedJson).OriginalValue;
            var draft = entry.State == EntityState.Added ? null : entry.Property(s => s.DraftJson).OriginalValue;
            if (entry.State == EntityState.Added || live != style.PublishedJson && style.PublishedJson != null)
            {
                PlanUsage.Require(plan, "Catalog");
            }
            if (style.PublishedJson != null && live == null)
            {
                published++;
            }
            bool Exceeds(string? before, string? after)
            {
                if (limit.Photos == null || before == after)
                {
                    return false;
                }
                int count = Photos(after);
                return count > limit.Photos && count > Photos(before);
            }
            if (Exceeds(draft, style.DraftJson) || Exceeds(live, style.PublishedJson))
            {
                throw PlanUsage.Limit("photos per style");
            }
        }
        CheckLimit(published, usage.Styles, limit.Styles, "published style");

        var members = Changes<TenantMembership>().ToArray();
        int customers = members.Count(e => e.State == EntityState.Added && e.Entity.Role == TenantRole.Customer)
            + Changes<WalkInCustomer>().Count(e => e.State == EntityState.Added);
        if (customers > 0)
        {
            PlanUsage.Require(plan, "Customers");
            CheckLimit(customers, usage.Customers, limit.Customers, "customer");
        }
        int staff = 0, learners = 0;
        foreach (var entry in members.Where(e => e.Entity.Role == TenantRole.TenantStaff && e.Entity.IsActive &&
            (e.State == EntityState.Added || !e.Property(m => m.IsActive).OriginalValue ||
                e.Property(m => m.Role).OriginalValue != TenantRole.TenantStaff)))
        {
            var user = entry.Entity.UserId;
            var job = db.StaffEmployments.Local.FirstOrDefault(j => j.TenantId == shop && j.UserId == user && j.EndedAtUtc == null)
                ?? await db.StaffEmployments.IgnoreQueryFilters().SingleAsync(j => j.TenantId == shop &&
                    j.UserId == user && j.EndedAtUtc == null, ct);
            if (job.EmploymentType == "Apprentice")
            {
                PlanUsage.Require(plan, "Learners");
                learners++;
            }
            else
            {
                PlanUsage.Require(plan, "Staff");
                staff++;
            }
        }
        CheckLimit(staff, usage.Staff, limit.Staff, "staff");
        CheckLimit(learners, usage.Learners, limit.Learners, "learner");

        var images = Changes<CatalogImage>().ToArray();
        if (images.Any(e => e.State == EntityState.Added))
        {
            PlanUsage.Require(plan, "Catalog");
            if (limit.Photos == 0)
            {
                throw PlanUsage.Limit("photos per style");
            }
        }
        long delta = images.Sum(e => e.State == EntityState.Deleted ? -e.Entity.Bytes : e.Entity.Bytes)
            + db.ChangeTracker.Entries<Tenant>().Where(e => e.Entity.Id == shop).Sum(e =>
                e.Entity.LogoBytes - e.Property(t => t.LogoBytes).OriginalValue)
            + designs.Where(e => e.State == EntityState.Added).Sum(e => e.Entity.PhotoBytes)
            + orders.Where(e => !designs.Any(d => d.Entity.OrderId == e.Entity.Id)).Sum(e =>
                e.Entity.PhotoBytes - (e.State == EntityState.Added ? 0 : e.Property(o => o.PhotoBytes).OriginalValue));
        // Checkout archives the existing cover. Only new uploads can block submission.
        long archived = orders.Where(e => e.State == EntityState.Added && e.Entity.Status == OrderStatus.Pending)
            .Sum(e => PlanUsage.ImageBytes(e.Entity.ChangesJson));
        if (delta > 0 && limit.StorageMb is int mb)
        {
            long max = mb * PlanUsage.Megabyte;
            if (delta > archived && usage.StorageBytes + delta > max)
            {
                throw PlanUsage.Limit("storage");
            }
        }
    }

    // Read committed changes within the same shop lock, including removals and plan changes.
    public static async Task NotifyAsync(AppDbContext db, Guid shop, BusinessTime time, DateTime now, CancellationToken ct)
    {
        var plan = await PlanUsage.Current(db, shop, now, ct);
        if (plan == null)
        {
            return;
        }
        var tenant = db.Tenants.Where(t => t.Id == shop);
        var state = await tenant.Select(t => new { t.CreatedByUserId, t.UsageAlertsJson }).SingleAsync(ct);
        var usage = await PlanUsage.Read(db, shop, time, now, ct);
        var alerts = JsonSerializer.Deserialize<Dictionary<string, int>>(state.UsageAlertsJson ?? "{}")!;
        var month = time.ToLocalTime(now).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var next = new Dictionary<string, int>();
        void Check(string resource, long used, long? limit, bool monthly = false)
        {
            if (limit is not > 0)
            {
                return;
            }
            string key = $"{plan.Id}:{resource}:{limit}:{(monthly ? month : "")}";
            int previous = alerts.GetValueOrDefault(key);
            int threshold = PlanUsage.Warning(used, limit.Value, previous, monthly);
            if (threshold > 0)
            {
                next[key] = threshold;
            }
            if (threshold > previous)
            {
                var notice = PlanUsage.Notice(shop, state.CreatedByUserId,
                    $"{resource} usage reached {threshold}%. Review your subscription or upgrade plan.", now);
                if (threshold == 100)
                {
                    notice.NextAttemptUtc = now;
                }
                db.Notifications.Add(notice);
            }
        }

        var limits = plan.Limits;
        Check("Monthly orders", usage.Orders, limits.Orders, true);
        Check("Monthly quotes", usage.Quotes, limits.Quotes, true);
        Check("Storage", usage.StorageBytes, limits.StorageMb * PlanUsage.Megabyte);
        Check("Staff", usage.Staff, limits.Staff);
        Check("Learners", usage.Learners, limits.Learners);
        Check("Published styles", usage.Styles, limits.Styles);
        Check("Customers", usage.Customers, limits.Customers);
        string? json = next.Count == 0 ? null : JsonSerializer.Serialize(next);
        if (json != state.UsageAlertsJson)
        {
            await tenant.ExecuteUpdateAsync(u => u.SetProperty(t => t.UsageAlertsJson, json), ct);
        }
    }
}
