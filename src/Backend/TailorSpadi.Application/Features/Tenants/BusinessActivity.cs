using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;

namespace TailorSpadi.Application.Features.Tenants;

public sealed record BusinessActivityQuery(string? Category, string? Search, int Page) : IQuery<BusinessActivityPage>;
public sealed record BusinessActivityPage(List<BusinessActivityRow> Items, bool HasMore);
public sealed record BusinessActivityRow(Guid Id, DateTime CreatedAtUtc, string Actor, string Action,
    string Detail, Guid? RecordId, string? PreviousValue, string? NewValue);

public sealed class BusinessActivityHandler(IAppDbContext db, CommerceAccess access)
    : IQueryHandler<BusinessActivityQuery, BusinessActivityPage>
{
    private const int PageSize = 25;

    public async ValueTask<BusinessActivityPage> Handle(BusinessActivityQuery query, CancellationToken ct)
    {
        Guid tenant = access.RequireManager();
        if (query.Page is < 1 or > 100000 || query.Search?.Length > 100
            || query.Category is not (null or "" or "business" or "production" or "payments" or "membership"))
        {
            throw ProblemException.BadRequest("invalid_activity_filter", "Check the activity filter and page.");
        }

        // Never expose authentication or platform audit events through the shop feed.
        var actions = new List<string>();
        if (query.Category is null or "" or "business")
        {
            actions.AddRange(["tenant.created", "settings.tracking"]);
        }
        if (query.Category is null or "" or "membership")
        {
            actions.AddRange(["membership.activated", "membership.deactivated"]);
            actions.AddRange(["staff.invite", "staff.edit", "staff.resend", "staff.cancel", "staff.accept",
                "staff.decline", "staff.profile", "staff.photo", "staff.deactivate", "staff.reactivate", "staff.remove", "staff.leave",
                "staff.role", "staff.access"]);
        }
        if (query.Category is null or "" or "production")
        {
            actions.Add("production.stage");
        }
        if ((query.Category is null or "" or "payments") && await PaymentSettings.EnabledAsync(db, tenant, ct))
        {
            actions.AddRange(["payment.recorded", "payment.corrected", "payment.deposit"]);
        }

        var rows = from entry in db.AuditLog.AsNoTracking()
                   join actor in db.Users on entry.UserId equals actor.Id
                   where entry.TenantId == tenant && actions.Contains(entry.Action)
                   select new { Entry = entry, Actor = actor.FirstName + " " + actor.LastName };
        if (query.Search?.Trim() is { Length: > 0 } term)
        {
            string text = term.ToLowerInvariant();
            rows = rows.Where(row => row.Actor.ToLower().Contains(text) || row.Entry.Detail.ToLower().Contains(text));
        }

        var items = await rows.OrderByDescending(row => row.Entry.CreatedAtUtc)
            .ThenByDescending(row => row.Entry.Id)
            .Skip((query.Page - 1) * PageSize).Take(PageSize + 1)
            .Select(row => new BusinessActivityRow(row.Entry.Id, row.Entry.CreatedAtUtc, row.Actor, row.Entry.Action,
                row.Entry.Detail, row.Entry.RecordId, row.Entry.PreviousValue, row.Entry.NewValue))
            .ToListAsync(ct);
        return new(items.Take(PageSize).ToList(), items.Count > PageSize);
    }
}
