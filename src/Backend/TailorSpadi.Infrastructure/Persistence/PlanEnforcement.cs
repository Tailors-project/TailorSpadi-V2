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
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            switch (entry.Entity)
            {
                case Tenant shop when entry.Property(nameof(Tenant.LogoBytes)).IsModified ||
                    entry.Property(nameof(Tenant.PlanSnapshotJson)).IsModified || entry.Property(nameof(Tenant.PlanEndsAtUtc)).IsModified:
                    shops.Add(shop.Id);
                    break;
                case ShopOrder order:
                    order.PhotoBytes = ImageBytes(order.ItemsJson, order.ChangesJson, order.PreparationJson, order.WorkJson);
                    shops.Add(order.TenantId);
                    break;
                case DesignRequest design:
                    design.PhotoBytes = ImageBytes(design.DesignJson);
                    shops.Add(design.TenantId);
                    break;
                case CatalogStyle or CatalogImage or StaffEmployment or TenantMembership or WalkInCustomer:
                    shops.Add(((ITenantOwned)entry.Entity).TenantId);
                    break;
            }
        }
        return shops.Order().ToArray();
    }

    private static long ImageBytes(params string?[] records)
    {
        long bytes = 0;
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
                    if (offset > 0 && text.StartsWith("data:image/", StringComparison.Ordinal))
                    {
                        int padding = text.EndsWith("==", StringComparison.Ordinal) ? 2 : text.EndsWith('=') ? 1 : 0;
                        bytes += Math.Max(0, (text.Length - offset - 8) / 4 * 3 - padding);
                    }
                    break;
            }
        }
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
        var notices = new List<string>();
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
        if (usage.Orders + accepted.Length >= limit.Orders &&
            (accepted.Length > 0 || orders.Any(e => e.State == EntityState.Added && e.Entity.Status == OrderStatus.Pending)))
        {
            notices.Add(accepted.Length > 0 && usage.Orders + accepted.Length > limit.Orders
                ? "An existing quotation was accepted above your monthly order allowance."
                : "Monthly order allowance reached. Upgrade or wait for the monthly reset to accept new orders.");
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
            + Changes<StaffEmployment>().Sum(e => e.Entity.PhotoBytes - e.Property(j => j.PhotoBytes).OriginalValue)
            + designs.Where(e => e.State == EntityState.Added).Sum(e => e.Entity.PhotoBytes)
            + orders.Where(e => !designs.Any(d => d.Entity.OrderId == e.Entity.Id)).Sum(e =>
                e.Entity.PhotoBytes - (e.State == EntityState.Added ? 0 : e.Property(o => o.PhotoBytes).OriginalValue));
        // Checkout archives the existing cover. Only new uploads can block submission.
        long archived = orders.Where(e => e.State == EntityState.Added && e.Entity.Status == OrderStatus.Pending)
            .Sum(e => ImageBytes(e.Entity.ChangesJson));
        if (delta > 0 && limit.StorageMb is int mb)
        {
            long max = mb * PlanUsage.Megabyte;
            if (delta > archived && usage.StorageBytes + delta > max)
            {
                throw PlanUsage.Limit("storage");
            }
            foreach (int percent in new[] { 80, 95, 100 })
            {
                long threshold = (max * percent + 99) / 100;
                if (usage.StorageBytes < threshold && usage.StorageBytes + delta >= threshold)
                {
                    notices.Add($"Storage has reached {percent}%. Remove unused files or review upgrade options.");
                }
            }
        }
        if (notices.Count > 0)
        {
            var owner = await db.Tenants.Where(t => t.Id == shop).Select(t => t.CreatedByUserId).SingleAsync(ct);
            db.Notifications.AddRange(notices.Select(message => PlanUsage.Notice(shop, owner, message, now)));
        }
    }
}
