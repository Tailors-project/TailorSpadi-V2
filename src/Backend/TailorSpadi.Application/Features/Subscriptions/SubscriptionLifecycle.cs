using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Subscriptions;

public sealed class SubscriptionLifecycle(IAppDbContext db, TimeProvider clock, BusinessTime time, Tenants.PlatformPolicy policy)
{
    public DateTime PeriodEnd(DateTime start, int months) =>
        time.ToUtc(time.ToLocalTime(start).DateTime.AddMonths(months));

    public void Notify(Tenant shop, string message, DateTime now, bool reminder = false)
    {
        var notice = PlanUsage.Notice(shop.Id, shop.CreatedByUserId, message, now);
        if (!reminder || policy.Settings.EmailReminders)
        {
            notice.NextAttemptUtc = now;
        }
        db.Notifications.Add(notice);
    }

    public void Store(Tenant shop, Subscription state, DateTime now)
    {
        var active = state.Current(now);
        var next = state.Upcoming(now).FirstOrDefault();
        if (state.LastPeriod != active?.Id)
        {
            state.ReminderDays = null;
            state.LastPeriod = active?.Id;
        }
        shop.PlanSnapshotJson = active == null ? null : JsonSerializer.Serialize(active.Terms);
        shop.PlanEndsAtUtc = active != null && active.End.AddDays(3) == state.GraceUntil ? state.GraceUntil : active?.End;
        shop.SubscriptionDueUtc = next?.Start ?? shop.PlanEndsAtUtc;
        if (active != null && next == null && active.End > now && active.Kind != "Complimentary")
        {
            int[] reminders = active.Kind == "Trial" ? [7, 3, 1] : [14, 7, 3, 1];
            int days = (int)Math.Ceiling((active.End - now).TotalDays);
            if (reminders.Contains(days) && state.ReminderDays != days)
            {
                Notify(shop, $"Your {active.Terms.Name} {Label(active)} ends in {days} day{(days == 1 ? "" : "s")}.", now, true);
                state.ReminderDays = days;
            }
            int upcoming = reminders.FirstOrDefault(d => d < days);
            if (upcoming > 0)
            {
                shop.SubscriptionDueUtc = active.End.AddDays(-upcoming);
            }
        }
        state.Revision = Guid.NewGuid();
        shop.SubscriptionJson = JsonSerializer.Serialize(state);
        shop.Touch(now);
    }

    private static string Label(SubscriptionPeriod period) => period.Kind == "Trial" ? "trial" : "subscription";

    public async Task ProcessDue(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (!await db.Tenants.AnyAsync(t => t.SubscriptionDueUtc <= now, ct))
        {
            return;
        }
        await policy.Load(db, ct);
        await using var transaction = await db.LockAdministratorsAsync(ct);
        var shops = await db.Tenants.Where(t => t.SubscriptionDueUtc <= now)
            .OrderBy(t => t.SubscriptionDueUtc).Take(50).ToListAsync(ct);
        foreach (var shop in shops)
        {
            var state = Subscription.Read(shop.SubscriptionJson);
            var previous = state.Periods.SingleOrDefault(p => p.Id == state.LastPeriod);
            var current = state.Current(now);
            if (state.GraceUntil <= now)
            {
                state.GraceUntil = null;
            }
            if (state.Schedule?.AtUtc <= now)
            {
                state.Schedule = null;
            }
            if (previous != null && previous.Id != current?.Id)
            {
                var target = current?.Terms.Name ?? "Free";
                Notify(shop, $"Your {previous.Terms.Name} {Label(previous)} ended. Your current plan is {target}.", now);
                db.Audit(clock, "subscription.period-end", null, shop.Id, recordId: previous.Id,
                    previousValue: previous.Terms.Name, newValue: target);
            }
            Store(shop, state, now);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.DiscardChanges();
    }
}
