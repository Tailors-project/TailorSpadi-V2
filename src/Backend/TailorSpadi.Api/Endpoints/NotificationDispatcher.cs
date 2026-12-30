using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Tenants;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;
using TailorSpadi.Infrastructure.Email;
using TailorSpadi.Infrastructure.Persistence;

namespace TailorSpadi.Api.Endpoints;

public sealed class NotificationDispatcher(IServiceScopeFactory scopes, IHubContext<NotificationHub> hub,
    TimeProvider clock, ILogger<NotificationDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await DispatchNextAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Notification queue unavailable ({ErrorType})", ex.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> DispatchNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTime now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Lock one committed outbox row across workers. The worker has no request tenant.
        var rows = await db.Notifications.FromSqlInterpolated($"""
            SELECT * FROM "Notifications"
            WHERE "BroadcastAtUtc" IS NULL OR "NextAttemptUtc" <= {now}
            ORDER BY "BroadcastAtUtc" NULLS FIRST, "CreatedAtUtc"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).IgnoreQueryFilters().ToListAsync(ct);
        if (rows.Count == 0)
        {
            return false;
        }

        var row = rows[0];
        if (!row.BroadcastAtUtc.HasValue)
        {
            // Broadcast only an invalidation. Each client reloads through the protected inbox.
            await hub.Clients.Group(NotificationHub.Group(row.TenantId, row.RecipientId)).SendAsync("InboxChanged", ct);
            row.BroadcastAtUtc = now;
        }
        else
        {
            await SendEmailAsync(db, scope.ServiceProvider, row, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task SendEmailAsync(AppDbContext db, IServiceProvider services, Notification row, CancellationToken ct)
    {
        bool billing = row.Path == "/backoffice/subscription";
        bool controls = row.Path == "/backoffice/settings";
        var target = await (from m in db.TenantMemberships.IgnoreQueryFilters()
                            join u in db.Users on m.UserId equals u.Id
                            join t in db.Tenants on m.TenantId equals t.Id
                            where m.TenantId == row.TenantId && m.UserId == row.RecipientId
                                && u.IsActive && ((controls || billing) && t.CreatedByUserId == u.Id ||
                                    !controls && !billing && m.IsActive && !m.OrderEmailsDisabled && t.Status == TenantStatus.Active &&
                                    (!row.Management || m.Role == TenantRole.TenantOwner))
                            select new { u.Email, t.Subdomain, t.BusinessName, t.LogoStorageKey, t.PrimaryColor,
                                Contact = t.Email, t.Status }).SingleOrDefaultAsync(ct);
        row.NextAttemptUtc = null;
        if (target?.Subdomain is null)
        {
            return;
        }

        var sender = services.GetRequiredService<IEmailSender>();
        if (sender is UnconfiguredEmailSender)
        {
            // An installation without SMTP still has a fully functional inbox.
            return;
        }

        var urls = services.GetRequiredService<IPublicUrlBuilder>();
        row.Attempts++;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            string link = target.Status == TenantStatus.Active
                ? urls.Tenant(target.Subdomain, row.Path) : urls.Platform("/businesses");
            var policy = services.GetRequiredService<PlatformPolicy>();
            if (controls || billing)
            {
                await policy.Load(db, timeout.Token);
            }
            var message = controls || billing
                ? BusinessMail.Create(target.Email, controls ? "Business access update" : "Subscription update", row.Message,
                    billing ? "View subscription" : "Review business access", link, policy.Settings.Name,
                    policy.LogoUrl, contact: policy.Contact, business: target.BusinessName)
                : BusinessMail.Create(target.Email, "Order update", row.Message, "View details", link, target.BusinessName,
                    target.LogoStorageKey == null ? null : urls.Tenant(target.Subdomain, "/api/tenant/current/logo"),
                    target.PrimaryColor, target.Contact,
                    urls.Tenant(target.Subdomain, row.Management ? "/backoffice/notifications" : "/customer/notifications"),
                    target.BusinessName);
            await sender.SendAsync(message, timeout.Token);
            row.EmailedAtUtc = clock.GetUtcNow().UtcDateTime;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            double delay = Math.Min(3600, 5 * Math.Pow(2, Math.Min(10, row.Attempts - 1)));
            row.NextAttemptUtc = clock.GetUtcNow().UtcDateTime.AddSeconds(delay);
            logger.LogWarning("Notification email attempt {Attempt} failed ({ErrorType})", row.Attempts, ex.GetType().Name);
        }
    }
}
