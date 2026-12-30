using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Support;

public sealed record AccessDecision(string Action, int Minutes = 0, string[]? Areas = null);
public sealed record SupportLookup(string Area, string? Key);
public sealed record AccessReason(string Reason);

public sealed class SupportAccess(IAppDbContext db, ICurrentUser user, TimeProvider clock)
{
    private static readonly string[] Areas = ["Orders", "Customers and measurements", "Payments", "Production", "Staff", "Business settings"];
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    internal Guid Actor => user.Id ?? throw Denied();
    internal bool Admin => user.Scope == AuthScope.Admin;
    internal static ProblemException Denied() => ProblemException.Forbidden("support_denied", "Support access is unavailable.");
    internal static ProblemException Invalid(string title) => ProblemException.BadRequest("support_input", title);

    internal Guid OwnerShop() => user.Scope == AuthScope.Tenant && user.Role == TenantRole.TenantOwner
        && user.TenantId is Guid id ? id : throw Denied();

    internal async Task<Guid> TicketShop(CancellationToken ct)
    {
        if (user.Scope != AuthScope.Platform)
        {
            return OwnerShop();
        }
        var actor = Actor;
        return await db.Tenants.Where(t => t.CreatedByUserId == actor && t.Status == Domain.Tenancy.TenantStatus.Suspended)
            .Select(t => (Guid?)t.Id).SingleOrDefaultAsync(ct) ?? throw Denied();
    }

    internal async Task RequireAdmin(CancellationToken ct)
    {
        if (!Admin || !await db.Users.AnyAsync(u => u.Id == Actor && u.IsActive && u.IsPlatformAdmin &&
                (u.AdminRole == AdminRole.Super || u.AdminRole == AdminRole.Support), ct))
        {
            throw Denied();
        }
    }

    private async Task<Guid> Shop(Guid? shop, CancellationToken ct)
    {
        if (!Admin)
        {
            return OwnerShop();
        }
        await RequireAdmin(ct);
        return shop is Guid id && await db.Tenants.AnyAsync(t => t.Id == id, ct) ? id : throw Denied();
    }

    public async Task<object> History(Guid? shop, CancellationToken ct)
    {
        Guid id = await Shop(shop, ct);
        var grants = await (from grant in db.SupportGrants
                            join admin in db.Users on grant.AdministratorId equals admin.Id
                            where grant.TenantId == id && (!Admin || grant.AdministratorId == Actor)
                            orderby grant.RequestedAtUtc descending
                            select new { grant, admin.Email }).ToListAsync(ct);
        var ids = grants.Select(row => row.grant.Id).ToArray();
        var reads = await db.AuditLog.Where(a => a.TenantId == id && a.Action == "support.view" &&
                a.RecordId != null && ids.Contains(a.RecordId.Value))
            .OrderByDescending(a => a.CreatedAtUtc).Select(a => new { a.RecordId, a.Detail, a.CreatedAtUtc }).ToListAsync(ct);
        var byGrant = reads.ToLookup(row => row.RecordId);
        var now = Now;
        return grants.Select(row => new
        {
            row.grant.Id, row.Email, row.grant.Reason, row.grant.RequestedAtUtc, row.grant.ApprovedAtUtc,
            row.grant.ExpiresAtUtc, row.grant.ClosedAtUtc, row.grant.Areas, Status = row.grant.Status(now),
            Reads = byGrant[row.grant.Id]
        });
    }

    public async Task Request(Guid shop, AccessReason input, CancellationToken ct)
    {
        await using var transaction = await db.LockAdministratorsAsync(ct);
        await RequireAdmin(ct);
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 500)
        {
            throw Invalid("Explain why you need access in up to 500 characters.");
        }
        var owner = await db.Tenants.Where(t => t.Id == shop).Select(t => (Guid?)t.CreatedByUserId).SingleOrDefaultAsync(ct)
            ?? throw Denied();
        var now = Now;
        if (await db.SupportGrants.AnyAsync(g => g.TenantId == shop && g.AdministratorId == Actor &&
                g.ClosedAtUtc == null && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > now), ct))
        {
            throw Invalid("You already have pending or active access for this business.");
        }
        var grant = new SupportGrant { TenantId = shop, AdministratorId = Actor, RequestedAtUtc = now, Reason = input.Reason.Trim() };
        db.SupportGrants.Add(grant);
        NotifyOwner(shop, owner, "A support administrator requested temporary access. Review it in Help & Support.");
        db.Audit(clock, "support.request", Actor, shop, recordId: grant.Id);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    internal void NotifyOwner(Guid shop, Guid owner, string message)
    {
        db.Notifications.Add(new Notification
        {
            TenantId = shop, RecipientId = owner, Management = true, CreatedAtUtc = Now,
            EventKey = "support-" + Guid.NewGuid().ToString("N"), Message = message, Path = "/backoffice/support"
        });
    }

    public async Task Decide(Guid id, AccessDecision decision, CancellationToken ct)
    {
        Guid shop = OwnerShop();
        await using var transaction = await db.LockAdministratorsAsync(ct);
        var grant = await db.SupportGrants.SingleOrDefaultAsync(g => g.Id == id && g.TenantId == shop, ct) ?? throw Denied();
        var now = Now;
        switch (decision.Action, grant.Status(now))
        {
            case ("approve", "Pending"):
                if (decision.Minutes is not (30 or 60 or 240 or 1440) || decision.Areas is not { Length: > 0 } areas ||
                    areas.Any(area => !Areas.Contains(area)))
                {
                    throw Invalid("Choose a duration and at least one permitted area.");
                }
                grant.Areas = areas.Distinct().ToArray();
                grant.ApprovedAtUtc = now;
                grant.ExpiresAtUtc = now.AddMinutes(decision.Minutes);
                break;
            case ("decline", "Pending"):
            case ("revoke", "Active"):
                grant.ClosedAtUtc = now;
                break;
            default:
                throw Invalid("This request cannot be changed. Refresh its status.");
        }
        grant.Revision = Guid.NewGuid();
        db.Audit(clock, "support." + decision.Action, Actor, shop, string.Join(", ", grant.Areas), id);
        await Save(ct);
        await transaction.CommitAsync(ct);
    }

    internal async Task Save(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ProblemException.Conflict("support_changed", "This request changed. Refresh and try again.");
        }
    }

    public async Task<object> View(Guid id, SupportLookup query, CancellationToken ct)
    {
        // Order reads and revocations consistently, including administrator deactivation.
        await using var transaction = await db.LockAdministratorsAsync(ct);
        await RequireAdmin(ct);
        var grant = await db.SupportGrants.SingleOrDefaultAsync(g => g.Id == id && g.AdministratorId == Actor, ct);
        if (grant == null || grant.Status(Now) != "Active" || !grant.Areas.Contains(query.Area))
        {
            throw Denied();
        }
        var key = query.Key?.Trim() ?? "";
        if (query.Area != "Business settings" && (key.Length == 0 || key.Length > 100))
        {
            throw Invalid("Enter a record identifier.");
        }
        Guid shop = grant.TenantId;
        // Only project the selected area. Never return serialized order, staff or measurement histories.
        var (record, fields) = await ReadRecord(shop, query.Area, key, ct);
        if (grant.Status(Now) != "Active")
        {
            throw Denied();
        }
        db.Audit(clock, "support.view", Actor, shop, query.Area + " · " + record, grant.Id);
        await Save(ct);
        await transaction.CommitAsync(ct);
        return new { fields, grant.ExpiresAtUtc };
    }

    private async Task<(string Record, Dictionary<string, string> Fields)> ReadRecord(Guid shop, string area, string key, CancellationToken ct)
    {
        var missing = ProblemException.NotFound("record", "No matching record in this business.");
        var fields = new Dictionary<string, string>();
        if (area == "Business settings")
        {
            var settings = await db.Tenants.Where(t => t.Id == shop).Select(t => new
                { t.BusinessName, t.OffersDelivery, t.PickupDisabled, t.PaymentTrackingDisabled }).SingleAsync(ct);
            fields["Business"] = settings.BusinessName;
            fields["Delivery"] = settings.OffersDelivery ? "Enabled" : "Disabled";
            fields["Pickup"] = settings.PickupDisabled ? "Disabled" : "Enabled";
            fields["Manual tracking"] = settings.PaymentTrackingDisabled ? "Disabled" : "Enabled";
            return (settings.BusinessName, fields);
        }
        if (area == "Staff")
        {
            var person = await (from job in db.StaffEmployments.IgnoreQueryFilters()
                                join account in db.Users on job.UserId equals account.Id
                                where job.TenantId == shop && job.StaffId == key && job.EndedAtUtc == null
                                select new { account.FirstName, account.LastName, job.WorkPhone, job.Roles, job.EmploymentType })
                .FirstOrDefaultAsync(ct) ?? throw missing;
            fields["Name"] = person.FirstName + " " + person.LastName;
            fields["Work phone"] = person.WorkPhone;
            fields["Roles"] = string.Join(", ", person.Roles);
            fields["Employment"] = person.EmploymentType;
            return (key, fields);
        }
        var orders = db.Orders.IgnoreQueryFilters().AsNoTracking().Where(o => o.TenantId == shop && o.Number == key);
        if (area == "Customers and measurements")
        {
            var customer = await db.WalkInCustomers.IgnoreQueryFilters().Where(c => c.TenantId == shop &&
                    (c.Phone == key || c.Email == key)).Select(c => new { c.Id, c.Name, c.Unit, c.MeasurementsJson }).FirstOrDefaultAsync(ct);
            if (customer != null)
            {
                fields["Customer"] = customer.Name;
                fields["Measurements (" + customer.Unit + ")"] = customer.MeasurementsJson;
                return (customer.Name + " " + customer.Id, fields);
            }
            var snapshot = await orders.Select(o => new { o.CustomerName, o.ItemsJson, o.PreparationJson }).SingleOrDefaultAsync(ct) ?? throw missing;
            fields["Customer"] = snapshot.CustomerName;
            var prepared = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(snapshot.PreparationJson)!;
            int index = 0;
            foreach (var item in JsonSerializer.Deserialize<OrderLine[]>(snapshot.ItemsJson)!)
            {
                for (int piece = 0; piece < item.Quantity; piece++)
                {
                    var current = prepared.GetValueOrDefault(index++);
                    var values = current?.Measurements ?? item.Measurements;
                    fields[$"Garment {index} ({current?.Unit ?? item.Unit})"] = string.Join(", ", values.Select(pair => $"{pair.Key} {pair.Value}"));
                }
            }
        }
        else if (area == "Orders")
        {
            var order = await orders.Select(o => new { o.Status, o.Quantity, o.CompletionDates, o.ItemsJson }).SingleOrDefaultAsync(ct) ?? throw missing;
            fields["Status"] = order.Status.ToString();
            fields["Quantity"] = order.Quantity.ToString();
            fields["Garments"] = string.Join(", ", JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!.Select(item => item.Name));
            fields["Completion dates"] = string.Join(", ", order.CompletionDates.Select(date => date.ToString("yyyy-MM-dd")));
        }
        else if (area == "Payments")
        {
            var payment = await orders.Select(o => new { o.Total, o.PaymentsJson, o.ChangesJson, o.Currency }).SingleOrDefaultAsync(ct) ?? throw missing;
            var book = PaymentBook.Read(payment.PaymentsJson, payment.ChangesJson);
            fields["Order total"] = $"{payment.Currency} {payment.Total:N2}";
            fields["Order outstanding"] = book.Balance(payment.Total).Outstanding.ToString("N2");
            foreach (var alteration in book.Alterations.Keys)
            {
                fields[$"Alteration {alteration} outstanding"] = book.Balance(payment.Total, alteration).Outstanding.ToString("N2");
            }
            int receipt = 0;
            foreach (var entry in book.Entries)
            {
                fields[$"Entry {++receipt} · {entry.AlterationId?.ToString() ?? "Order"}"] = $"{entry.ReceivedAtUtc:u} · {entry.Amount:N2} · {entry.Method}";
            }
        }
        else if (area == "Production")
        {
            var order = await orders.Select(o => new { o.WorkJson, o.Quantity, o.ChangesJson }).SingleOrDefaultAsync(ct) ?? throw missing;
            var plan = order.WorkJson == null ? new WorkPlan() : JsonSerializer.Deserialize<WorkPlan>(order.WorkJson)!;
            var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
            for (int index = 0; index < order.Quantity; index++)
            {
                fields[$"Garment {index + 1}"] = changes.Stage(index);
            }
            foreach (var (index, steps) in plan.Garments)
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    fields[$"Garment {index + 1} · {WorkPlan.Stages[i]}"] = steps[i].Result ??
                        (steps[i].Blocked ? "Blocked" : steps[i].Started ? "In progress" : "Pending");
                }
            }
        }
        else
        {
            throw Denied();
        }
        return (key, fields);
    }
}
