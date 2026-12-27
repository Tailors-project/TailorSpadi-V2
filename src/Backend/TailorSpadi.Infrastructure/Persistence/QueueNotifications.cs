using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Infrastructure.Persistence;

internal static class QueueNotifications
{
    // Capture tracked changes before EF opens the write transaction. The same SaveChanges
    // persists both the business state and outbox, including optimistic concurrency checks.
    internal static async Task CaptureAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        foreach (var row in db.ChangeTracker.Entries<ShopOrder>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            var order = row.Entity;
            foreach (var alert in OrderAlerts.ForOrder(order, row.State == EntityState.Added,
                row.Property(o => o.ReviewedAtUtc).IsModified, row.Property(o => o.ChangesJson).OriginalValue,
                row.Property(o => o.FulfillmentVersion).IsModified, row.Property(o => o.PreparationJson).OriginalValue))
            {
                await QueueAsync(db, order.TenantId, order.UserId!.Value, order.Id.ToString(),
                    alert with { Message = $"{order.Number} · {alert.Message}" }, now, ct);
            }
        }

        foreach (var row in db.ChangeTracker.Entries<DesignRequest>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            var design = row.Entity;
            await QueueAsync(db, design.TenantId, design.UserId, $"designs/{design.Id}",
                OrderAlerts.Design(design, row.State == EntityState.Added), now, ct);
        }
    }

    private static async Task QueueAsync(AppDbContext db, Guid tenant, Guid customer, string target, OrderAlert alert,
        DateTime now, CancellationToken ct)
    {
        var recipients = await db.TenantMemberships.Where(m => m.TenantId == tenant && m.IsActive &&
                (alert.Management ? m.Role == TenantRole.TenantOwner : m.UserId == customer))
            .Select(m => new { m.UserId, m.OrderEmailsDisabled }).ToListAsync(ct);
        foreach (var member in recipients)
        {
            if (db.Notifications.Local.Any(n => n.EventKey == alert.Key && n.RecipientId == member.UserId))
            {
                continue;
            }

            db.Notifications.Add(new Notification
            {
                TenantId = tenant,
                RecipientId = member.UserId,
                Management = alert.Management,
                EventKey = alert.Key,
                Path = (alert.Management ? "/backoffice/orders/" : "/customer/orders/") + target,
                Message = alert.Message,
                CreatedAtUtc = now,
                NextAttemptUtc = member.OrderEmailsDisabled ? null : now
            });
        }
    }
}
