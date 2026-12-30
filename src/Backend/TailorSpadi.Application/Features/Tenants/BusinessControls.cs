using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Tenants;

public sealed record BusinessAction(string Action, Guid Version, string? Reason = null, string? Category = null,
    DateTimeOffset? Until = null, bool Confirm = false, bool Override = false, decimal? Balance = null, DateTime? LocalUntil = null);

public sealed class BusinessControls(IAppDbContext db, ICurrentUser user, ITenantCache cache, TimeProvider clock, Time.BusinessTime time)
{
    private static readonly string[] Categories = ["Fraudulent activity", "Policy violation", "Security concern", "Platform misuse"];
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static ProblemException Denied() => ProblemException.Forbidden("business_denied", "Business controls are unavailable.");
    private static ProblemException Invalid(string message) => ProblemException.BadRequest("business_action", message);

    private Guid Owner() => user.Scope == AuthScope.Tenant && user.Role == TenantRole.TenantOwner &&
        user.TenantId is Guid shop ? shop : throw Denied();

    private async Task<bool> Administrator(CancellationToken ct)
    {
        var role = user.Scope == AuthScope.Admin ? await db.Users.Where(u => u.Id == user.Id && u.IsActive && u.IsPlatformAdmin)
            .Select(u => u.AdminRole).SingleOrDefaultAsync(ct) : null;
        return role switch { AdminRole.Super => true, AdminRole.Operations => false, _ => throw Denied() };
    }

    private async Task<Tenant> Shop(Guid id, CancellationToken ct) =>
        await db.Tenants.SingleOrDefaultAsync(s => s.Id == id && s.Subdomain != null, ct) ??
            throw Invalid("Select a registered business.");

    private async Task<(int Pending, int Unfinished, decimal Balance)> Obligations(Guid id, CancellationToken ct)
    {
        var orders = db.Orders.IgnoreQueryFilters().AsNoTracking().Where(o => o.TenantId == id);
        int pending = await orders.CountAsync(o => o.Status == OrderStatus.Pending, ct);
        bool tracking = !await db.Tenants.AnyAsync(t => t.Id == id && t.PaymentTrackingDisabled, ct);
        int unfinished = 0;
        decimal balance = 0;
        await foreach (var order in orders.Where(o => o.Status == OrderStatus.Accepted).AsAsyncEnumerable().WithCancellation(ct))
        {
            var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
            unfinished += Enumerable.Range(0, order.Quantity).Count(i => !changes.Cancelled.Contains(i) && !changes.Fulfilled(i));
            unfinished += changes.Alterations.Count(a => a.Active);
            if (tracking || order.PaymentsJson != null)
            {
                var book = PaymentBook.Read(order);
                balance += book.Balance(order.Total).Outstanding +
                    book.Alterations.Keys.Sum(key => book.Balance(order.Total, key).Outstanding);
            }
        }
        return (pending, unfinished, balance);
    }

    public async Task<object> Read(Guid? business, CancellationToken ct)
    {
        bool admin = business.HasValue;
        bool super = admin && await Administrator(ct);
        var shop = await Shop(business ?? Owner(), ct);
        var due = await Obligations(shop.Id, ct);
        return new
        {
            shop.BusinessName, Status = shop.Status.ToString(), Version = shop.ConcurrencyStamp, super, Categories,
            shop.SuspensionCategory, shop.SuspensionReason, shop.SuspensionEndsUtc, shop.ClosureRequestedUtc,
            Blocked = due.Pending > 0 || due.Unfinished > 0 || due.Balance > (shop.AcknowledgedBalance ?? 0),
            Obligations = admin ? null : new { due.Pending, due.Unfinished, due.Balance }
        };
    }

    public async Task<object?> Restricted(CancellationToken ct)
    {
        if (user.Scope != AuthScope.Platform || user.Id == null)
        {
            throw Denied();
        }
        return await db.Tenants.Where(s => s.CreatedByUserId == user.Id && s.Status == TenantStatus.Suspended)
            .Select(s => new { s.BusinessName, s.SuspensionReason, s.SuspensionCategory, s.SuspensionEndsUtc })
            .SingleOrDefaultAsync(ct);
    }

    public async Task Change(Guid? business, BusinessAction input, CancellationToken ct)
    {
        await using var tx = await db.LockAdministratorsAsync(ct);
        bool admin = business.HasValue;
        bool super = admin && await Administrator(ct);
        var shop = await Shop(business ?? Owner(), ct);
        if (shop.ConcurrencyStamp != input.Version || shop.Status == TenantStatus.Deactivated)
        {
            throw ProblemException.Conflict("business_changed", "Refresh the business before making another change.");
        }
        var now = Now;
        string reason = input.Reason?.Trim() ?? "";
        if (reason.Length > 200 || admin && reason.Length == 0)
        {
            throw Invalid("Provide a reason of up to 200 characters.");
        }
        string message;
        switch (input.Action)
        {
            case "suspend" when admin && shop.Status == TenantStatus.Active:
                DateTime? until = input.Until?.UtcDateTime;
                if (input.LocalUntil is DateTime local)
                {
                    if (until != null)
                    {
                        throw Invalid("Choose one end date.");
                    }
                    try
                    {
                        until = time.ToUtc(local);
                    }
                    catch (ArgumentException)
                    {
                        throw Invalid("Choose a valid, unambiguous time in the platform time zone.");
                    }
                }
                if (!Categories.Contains(input.Category) || until <= now)
                {
                    throw Invalid("Select a category and choose a future end date or leave it blank.");
                }
                shop.Status = TenantStatus.Suspended;
                shop.SuspensionCategory = input.Category;
                shop.SuspensionReason = reason;
                shop.SuspensionEndsUtc = until;
                await Revoke(shop, now, ct);
                message = $"Your business is suspended. {input.Category}. {reason} Sign in to your personal account for support.";
                break;
            case "reactivate" when admin && shop.Status == TenantStatus.Suspended:
                message = Reactivate(shop);
                break;
            case "request" when !admin && shop.Status == TenantStatus.Active && shop.ClosureRequestedUtc == null:
                var obligations = await Obligations(shop.Id, ct);
                if (!input.Confirm || obligations.Pending > 0 || obligations.Unfinished > 0 ||
                    obligations.Balance > 0 && input.Balance != obligations.Balance)
                {
                    throw Invalid("Resolve pending and unfinished work and acknowledge the current balance and closure consequences.");
                }
                shop.ClosureRequestedUtc = now;
                shop.AcknowledgedBalance = obligations.Balance;
                message = "Your closure request is awaiting Super Admin review.";
                break;
            case "decline" when super && shop.ClosureRequestedUtc != null:
                shop.ClosureRequestedUtc = null;
                shop.AcknowledgedBalance = null;
                message = "Closure request declined. " + reason;
                break;
            case "close" when super:
                var due = await Obligations(shop.Id, ct);
                if (!input.Confirm || !input.Override && (due.Pending > 0 || due.Unfinished > 0 ||
                    due.Balance > (shop.AcknowledgedBalance ?? 0)))
                {
                    throw Invalid("Confirm permanent closure. Unresolved obligations require an explicit override and reason.");
                }
                if (input.Override)
                {
                    db.Audit(clock, "admin.closure-override", user.Id, shop.Id, reason);
                }
                var state = Subscription.Read(shop.SubscriptionJson);
                if (state.Pending is Guid pending)
                {
                    var payment = await db.SubscriptionPayments.IgnoreQueryFilters()
                        .SingleAsync(p => p.TenantId == shop.Id && p.Id == pending, ct);
                    payment.ReviewedAtUtc = now;
                    payment.ReviewedBy = user.Id;
                    payment.Rejection = "Business closed before verification. Reconcile the transfer manually.";
                    state.Pending = null;
                    shop.SubscriptionJson = JsonSerializer.Serialize(state);
                    db.Audit(clock, "subscription.closed-pending", user.Id, shop.Id, payment.Rejection, recordId: pending);
                }
                shop.Status = TenantStatus.Deactivated;
                shop.SuspensionEndsUtc = null;
                shop.ClosureRequestedUtc = null;
                shop.SubscriptionDueUtc = null;
                await Revoke(shop, now, ct);
                message = "Your business has been permanently closed. " + reason;
                break;
            default:
                throw Denied();
        }
        Save(shop, input.Action, user.Id, reason, message, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        cache.Invalidate(shop.Subdomain!);
    }

    private async Task Revoke(Tenant shop, DateTime now, CancellationToken ct)
    {
        foreach (var grant in await db.SupportGrants.Where(g => g.TenantId == shop.Id && g.ClosedAtUtc == null).ToListAsync(ct))
        {
            grant.ClosedAtUtc = now;
            grant.Revision = Guid.NewGuid();
        }
        var members = await db.TenantMemberships.IgnoreQueryFilters().Where(m => m.TenantId == shop.Id)
            .ToDictionaryAsync(m => m.UserId, ct);
        foreach (var member in members.Values)
        {
            member.StaffSessionId = Guid.NewGuid();
        }
        foreach (var token in await db.RefreshTokens.Where(t => t.TenantId == shop.Id && t.RevokedAtUtc == null).ToListAsync(ct))
        {
            token.Revoke(now);
        }
        if (shop.Status != TenantStatus.Deactivated)
        {
            return;
        }
        foreach (var job in await db.StaffEmployments.IgnoreQueryFilters().Where(j => j.TenantId == shop.Id && j.EndedAtUtc == null).ToListAsync(ct))
        {
            if (job.EmploymentType == "Apprentice")
            {
                var training = Training.Read(job);
                training.Offer = null;
                if (training.Status != "Completed")
                {
                    training.Status = "Withdrawn";
                }
                training.Outcome = "Business closed";
                training.Store(job);
            }
            await StaffMemberships.EndAsync(db, job, members[job.UserId], "Business closed", now, ct);
            job.Revision = Guid.NewGuid();
        }
        foreach (var member in members.Values)
        {
            member.IsActive = false;
            if (member.IsBackofficeRole)
            {
                member.Role = TenantRole.FormerStaff;
            }
        }
        foreach (var invite in await db.StaffInvitations.IgnoreQueryFilters().Where(i => i.TenantId == shop.Id && i.Status == "Pending").ToListAsync(ct))
        {
            invite.Status = "Cancelled";
            invite.Revision = Guid.NewGuid();
        }
    }

    private static string Reactivate(Tenant shop)
    {
        shop.Status = TenantStatus.Active;
        shop.SuspensionCategory = null;
        shop.SuspensionReason = null;
        shop.SuspensionEndsUtc = null;
        return "Your business is active again. Sign in again to open your workspace.";
    }

    private void Save(Tenant shop, string action, Guid? actor, string reason, string message, DateTime now)
    {
        shop.Touch(now);
        db.Audit(clock, "tenant." + action, actor, shop.Id, reason, newValue: shop.SuspensionCategory ?? shop.Status.ToString());
        var notice = PlanUsage.Notice(shop.Id, shop.CreatedByUserId, message, now);
        notice.Path = "/backoffice/settings";
        notice.NextAttemptUtc = now;
        db.Notifications.Add(notice);
    }

    public async Task ReactivateDue(CancellationToken ct)
    {
        var now = Now;
        if (!await db.Tenants.AnyAsync(t => t.SuspensionEndsUtc <= now, ct))
        {
            return;
        }
        await using var tx = await db.LockAdministratorsAsync(ct);
        var shops = await db.Tenants.Where(t => t.SuspensionEndsUtc <= now && t.Status == TenantStatus.Suspended)
            .Take(100).ToListAsync(ct);
        foreach (var shop in shops)
        {
            Save(shop, "reactivate", null, "Scheduled suspension ended", Reactivate(shop), now);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        foreach (var shop in shops)
        {
            cache.Invalidate(shop.Subdomain!);
        }
    }
}
