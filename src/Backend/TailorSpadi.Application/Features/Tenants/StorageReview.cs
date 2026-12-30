using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Tenants;

public sealed class StorageReview(IAppDbContext db, IFileStorage storage, TimeProvider clock, ICurrentUser user)
{
    public async Task<object> StatusAsync(CancellationToken ct)
    {
        var issues = await db.Tenants.Where(t => t.MissingImages.Length > 0)
            .Select(t => new { t.BusinessName, t.MissingImages, t.StorageCheckedAtUtc }).ToListAsync(ct);
        return new { Issues = issues, LastCheck = await db.Tenants.MaxAsync(t => t.StorageCheckedAtUtc, ct) };
    }

    public async Task CheckAsync(bool manual, CancellationToken ct)
    {
        var due = clock.GetUtcNow().UtcDateTime.AddDays(-1);
        var ids = await db.Tenants.Where(t => manual || t.StorageCheckedAtUtc == null || t.StorageCheckedAtUtc <= due)
            .Select(t => t.Id).ToListAsync(ct);
        foreach (var id in ids)
        {
            await CheckShopAsync(id, ct);
        }
    }

    private async Task CheckShopAsync(Guid id, CancellationToken ct)
    {
        var shop = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct);
        if (shop == null)
        {
            return;
        }

        var missing = new List<Guid>();
        var sizes = new Dictionary<Guid, long>();
        async Task ReadAsync(Guid record, string key, long previous)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (await storage.ReadAsync(key, ct) is { Length: > 0 } bytes)
                    {
                        if (previous != bytes.LongLength)
                        {
                            sizes[record] = bytes.LongLength;
                        }
                        return;
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested &&
                    ex is IOException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException)
                {
                    // Keep the last known size when storage is temporarily unreachable.
                }
                if (attempt == 0)
                {
                    await Task.Delay(250, ct);
                }
            }
            missing.Add(record);
        }

        if (shop.LogoStorageKey != null)
        {
            await ReadAsync(id, shop.LogoStorageKey, shop.LogoBytes);
        }
        else if (shop.LogoBytes != 0)
        {
            sizes[id] = 0;
        }
        var images = db.CatalogImages.IgnoreQueryFilters().Where(i => i.TenantId == id);
        foreach (var image in await images.AsNoTracking().ToListAsync(ct))
        {
            await ReadAsync(image.Id, image.StorageKey, image.Bytes);
        }

        var corrections = await RecountAsync(id, ct);
        // Keep network reads outside the transaction. Discard stale or duplicate scans.
        await using var tx = await db.LockStorageAsync(id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var current = db.Tenants.Where(t => t.Id == id && t.StorageCheckedAtUtc == shop.StorageCheckedAtUtc &&
            t.LogoStorageKey == shop.LogoStorageKey);
        var existing = await images.Select(i => i.Id).ToListAsync(ct);
        Guid[] flags = missing.Where(key => key == id || existing.Contains(key)).ToArray();
        if (await current.ExecuteUpdateAsync(update => update.SetProperty(t => t.StorageCheckedAtUtc, now)
            .SetProperty(t => t.MissingImages, flags), ct) == 0)
        {
            return;
        }

        foreach (var (key, size) in sizes)
        {
            int corrected = key == id
                ? await db.Tenants.Where(t => t.Id == id).ExecuteUpdateAsync(u => u.SetProperty(t => t.LogoBytes, size), ct)
                : await images.Where(i => i.Id == key).ExecuteUpdateAsync(u => u.SetProperty(i => i.Bytes, size), ct);
            if (corrected > 0)
            {
                db.Audit(clock, "storage.corrected", user.Id, id, recordId: key);
            }
        }
        foreach (var key in flags.Except(shop.MissingImages))
        {
            db.Audit(clock, "storage.unavailable", user.Id, id, recordId: key);
        }
        foreach (var key in shop.MissingImages.Except(flags))
        {
            db.Audit(clock, "storage.resolved", user.Id, id, recordId: key);
        }
        foreach (var (key, order, previous, corrected) in corrections)
        {
            int rows = order
                ? await db.Orders.IgnoreQueryFilters().Where(o => o.TenantId == id && o.Id == key && o.PhotoBytes == previous)
                    .ExecuteUpdateAsync(u => u.SetProperty(o => o.PhotoBytes, corrected), ct)
                : await db.DesignRequests.IgnoreQueryFilters().Where(d => d.TenantId == id && d.Id == key && d.PhotoBytes == previous)
                    .ExecuteUpdateAsync(u => u.SetProperty(d => d.PhotoBytes, corrected), ct);
            if (rows > 0)
            {
                db.Audit(clock, "storage.corrected", user.Id, id, recordId: key);
            }
        }
        await db.RefreshUsageAsync(id, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.DiscardChanges();
    }

    private async Task<List<(Guid Id, bool Order, long Previous, long Corrected)>> RecountAsync(Guid id, CancellationToken ct)
    {
        var corrections = new List<(Guid, bool, long, long)>();
        var orders = db.Orders.IgnoreQueryFilters().Where(o => o.TenantId == id);
        var designs = db.DesignRequests.IgnoreQueryFilters().Where(d => d.TenantId == id && d.OrderId == null);
        var orderRows = orders.Select(o => new { o.Id, o.ItemsJson, o.ChangesJson, o.PreparationJson, o.WorkJson, o.PhotoBytes });
        await foreach (var order in orderRows.AsAsyncEnumerable().WithCancellation(ct))
        {
            long size = PlanUsage.ImageBytes(order.ItemsJson, order.ChangesJson, order.PreparationJson, order.WorkJson);
            if (size != order.PhotoBytes)
            {
                corrections.Add((order.Id, true, order.PhotoBytes, size));
            }
        }
        var designRows = designs.Select(d => new { d.Id, d.DesignJson, d.PhotoBytes });
        await foreach (var design in designRows.AsAsyncEnumerable().WithCancellation(ct))
        {
            long size = PlanUsage.ImageBytes(design.DesignJson);
            if (size != design.PhotoBytes)
            {
                corrections.Add((design.Id, false, design.PhotoBytes, size));
            }
        }
        return corrections;
    }
}
