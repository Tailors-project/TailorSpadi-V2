using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Identity;

public sealed record DirectoryFilter(string? Search, string? Status, string? Country, string? State,
    DateOnly? Registered, bool? Complete, int? Page);

public sealed class AdminDirectory(IAppDbContext db, ICurrentUser caller, TimeProvider clock, BusinessTime time, IFileStorage files)
{
    private async Task<AdminRole> Role(CancellationToken ct)
    {
        if (caller.Scope == AuthScope.Admin && await db.Users.Where(user => user.Id == caller.Id &&
                user.IsActive && user.IsPlatformAdmin).Select(user => user.AdminRole).SingleOrDefaultAsync(ct) is { } role)
        {
            return role;
        }
        throw ProblemException.Forbidden("admin_denied", "Administrator access is required.");
    }

    public async Task<object> Accounts(CancellationToken ct)
    {
        if (await Role(ct) != AdminRole.Super)
        {
            throw ProblemException.Forbidden("admin_denied", "Super Admin access is required.");
        }
        var now = clock.GetUtcNow().UtcDateTime;
        var accounts = await db.Users.Where(u => u.IsPlatformAdmin).OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email, Role = u.AdminRole.ToString(), Self = u.Id == caller.Id,
                Status = u.ArchivedAtUtc != null ? "Archived" : u.IsActive ? "Active" : "Inactive" }).ToListAsync(ct);
        var invitations = await db.AdminInvitations.Where(i => i.ClosedAtUtc == null).OrderBy(i => i.ExpiresAtUtc)
            .Select(i => new { i.Id, i.Email, Role = i.Role.ToString(), i.ExpiresAtUtc, Expired = i.ExpiresAtUtc <= now }).ToListAsync(ct);
        return new { accounts, invitations };
    }

    private async Task<object> Usage(Guid? tenant, CancellationToken ct)
    {
        var jobs = db.StaffEmployments.IgnoreQueryFilters().Where(j => (tenant == null || j.TenantId == tenant)
            && j.EndedAtUtc == null && j.OfferExpiresAtUtc == null);
        int members = await db.TenantMemberships.IgnoreQueryFilters().CountAsync(m => (tenant == null || m.TenantId == tenant)
            && m.Role == TenantRole.Customer && m.IsActive, ct);
        int walkIns = await db.WalkInCustomers.IgnoreQueryFilters().CountAsync(c => tenant == null || c.TenantId == tenant, ct);
        return new
        {
            Customers = members + walkIns,
            Staff = await jobs.CountAsync(j => j.EmploymentType != "Apprentice", ct),
            Learners = await jobs.CountAsync(j => j.EmploymentType == "Apprentice", ct),
            Orders = await db.Orders.IgnoreQueryFilters().CountAsync(o => tenant == null || o.TenantId == tenant, ct),
            PublishedStyles = await db.CatalogStyles.IgnoreQueryFilters().CountAsync(s =>
                (tenant == null || s.TenantId == tenant) && s.PublishedJson != null, ct),
            StorageBytes = files.BusinessBytes(tenant, ct)
        };
    }

    public async Task<object> Overview(CancellationToken ct)
    {
        var role = await Role(ct);
        var month = time.ToLocalTime(clock.GetUtcNow());
        var start = time.GetUtcDayBounds(new DateOnly(month.Year, month.Month, 1)).Start;
        var totals = await db.Tenants.GroupBy(t => t.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() }).ToDictionaryAsync(t => t.Status, t => t.Count, ct);
        var businesses = new
        {
            Registered = totals.Values.Sum() - totals.GetValueOrDefault(TenantStatus.Onboarding),
            Active = totals.GetValueOrDefault(TenantStatus.Active),
            Suspended = totals.GetValueOrDefault(TenantStatus.Suspended),
            Deactivated = totals.GetValueOrDefault(TenantStatus.Deactivated),
            NewThisMonth = await db.Tenants.CountAsync(t => t.Status != TenantStatus.Onboarding && t.CreatedAtUtc >= start, ct),
            Incomplete = totals.GetValueOrDefault(TenantStatus.Onboarding)
        };
        var activity = role == AdminRole.Super ? await db.AuditLog.Where(a => a.Action.StartsWith("admin."))
            .OrderByDescending(a => a.CreatedAtUtc).Take(20)
            .Select(a => new { a.Action, a.CreatedAtUtc, a.RecordId, a.PreviousValue, a.NewValue,
                Actor = db.Users.Where(u => u.Id == a.UserId).Select(u => u.Email).FirstOrDefault() }).ToListAsync(ct) : null;
        int? failedEmails = role == AdminRole.Super ? await db.AuditLog.CountAsync(a => a.Action == "email.failed", ct) : null;
        var now = clock.GetUtcNow().UtcDateTime;
        var support = role is AdminRole.Super or AdminRole.Support ? new
        {
            Pending = await db.SupportTickets.CountAsync(t => t.VerifiedAtUtc != null && t.AwaitingSupport, ct),
            Active = await db.SupportGrants.CountAsync(g => g.ClosedAtUtc == null && g.ExpiresAtUtc > now &&
                (role == AdminRole.Super || g.AdministratorId == caller.Id), ct)
        } : null;
        return new { Role = role.ToString(), businesses, activity, failedEmails, support,
            Usage = role == AdminRole.Subscription ? null : await Usage(null, ct) };
    }

    public async Task<object> Search(DirectoryFilter filter, CancellationToken ct)
    {
        await Role(ct);
        var query = from shop in db.Tenants
                    join owner in db.Users on shop.CreatedByUserId equals owner.Id
                    select new { shop, owner };
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.shop.BusinessName.ToLower().Contains(term) || x.shop.Email.ToLower().Contains(term)
                || x.shop.Phone.Contains(term) || x.shop.Address.ToLower().Contains(term)
                || (x.shop.Subdomain ?? "").Contains(term) || x.owner.Phone.Contains(term)
                || x.owner.Email.ToLower().Contains(term) || (x.owner.FirstName + " " + x.owner.LastName).ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<TenantStatus>(filter.Status, out var status) || !Enum.IsDefined(status))
            {
                throw ProblemException.BadRequest("status", "Choose a valid business status.");
            }
            query = query.Where(x => x.shop.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(filter.Country))
        {
            query = query.Where(x => x.shop.Country.ToLower() == filter.Country.Trim().ToLower());
        }
        if (!string.IsNullOrWhiteSpace(filter.State))
        {
            query = query.Where(x => x.shop.State.ToLower() == filter.State.Trim().ToLower());
        }
        if (filter.Complete is bool complete)
        {
            query = query.Where(x => (x.shop.Status != TenantStatus.Onboarding) == complete);
        }
        if (filter.Registered is DateOnly day)
        {
            if (day.Year is 1 or 9999)
            {
                throw ProblemException.BadRequest("date", "Choose a valid date.");
            }
            var (start, end) = time.GetUtcDayBounds(day);
            query = query.Where(x => x.shop.CreatedAtUtc >= start && x.shop.CreatedAtUtc < end);
        }
        int page = Math.Clamp(filter.Page ?? 1, 1, 1000000);
        var rows = await query.OrderByDescending(x => x.shop.CreatedAtUtc).ThenBy(x => x.shop.Id)
            .Skip((page - 1) * 20).Take(20).Select(x => new { x.shop.Id, x.shop.BusinessName,
                Owner = x.owner.FirstName + " " + x.owner.LastName, x.shop.Subdomain, x.shop.CreatedAtUtc,
                Status = x.shop.Status.ToString(), x.shop.State, x.shop.Country }).ToListAsync(ct);
        return new { rows, page, Total = await query.CountAsync(ct) };
    }

    public async Task<object> Profile(Guid id, CancellationToken ct)
    {
        var role = await Role(ct);
        var overview = await (from shop in db.Tenants
                              join owner in db.Users on shop.CreatedByUserId equals owner.Id
                              where shop.Id == id
                              select new { shop.BusinessName, shop.Subdomain, shop.CreatedAtUtc, Status = shop.Status.ToString(),
                                  shop.Address, shop.City, shop.State, shop.Country, shop.Phone, shop.Email,
                                  Owner = owner.FirstName + " " + owner.LastName, OwnerEmail = owner.Email, OwnerPhone = owner.Phone })
            .SingleOrDefaultAsync(ct) ?? throw ProblemException.NotFound("business", "Business not found.");
        // Never surface tenant audit details, which may include private customer and payment information.
        var activity = await db.AuditLog.Where(a => a.TenantId == id && (a.Action.StartsWith("admin.") ||
                a.Action == "tenant.created" || a.Action.StartsWith("business.status")))
            .OrderByDescending(a => a.CreatedAtUtc).Take(50).Select(a => new { a.Action, a.CreatedAtUtc }).ToListAsync(ct);
        return new { overview, activity, Usage = role == AdminRole.Subscription ? null : await Usage(id, ct) };
    }
}
