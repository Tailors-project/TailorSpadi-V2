using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record InboxItem(Guid Id, string Message, string Path, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
public sealed record InboxPage(int Unread, bool EmailEnabled, List<InboxItem> Items, bool HasMore);
public sealed record GetInbox(int Page) : IQuery<InboxPage>;
public sealed record MarkRead(Guid? Id) : ICommand<bool>;
public sealed record SetOrderEmails(bool Enabled) : ICommand<bool>;

public sealed class NotificationInbox(IAppDbContext db, CommerceAccess access, ICurrentUser current, TimeProvider clock)
    : IQueryHandler<GetInbox, InboxPage>, ICommandHandler<MarkRead, bool>, ICommandHandler<SetOrderEmails, bool>
{
    private IQueryable<Notification> Mine()
    {
        Guid recipient = access.UserId;
        bool management = current.Role is { } role && Permissions.Has(role, Permissions.ManageBusiness);
        bool tasks = access.Can(StaffPermission.AssignWork) || access.Can(StaffPermission.ViewAssignedWork);
        bool schedules = access.Can(StaffPermission.AssignWork);
        return db.Notifications.Where(n => n.RecipientId == recipient && (!n.Management || management)
            && (tasks || n.Path != "/backoffice/tasks") && (schedules || n.Path != "/backoffice/tasks?all=1"));
    }

    private IQueryable<TenantMembership> Membership()
    {
        Guid recipient = access.UserId;
        return db.TenantMemberships.Where(m => m.UserId == recipient && m.IsActive);
    }

    public async ValueTask<InboxPage> Handle(GetInbox request, CancellationToken ct)
    {
        const int size = 20;
        var rows = Mine();
        int unread = await rows.CountAsync(n => n.ReadAtUtc == null, ct);
        bool enabled = await Membership().AnyAsync(m => !m.OrderEmailsDisabled, ct);
        var items = await rows.OrderByDescending(n => n.CreatedAtUtc).ThenByDescending(n => n.Id)
            .Skip((Math.Clamp(request.Page, 1, int.MaxValue / size) - 1) * size).Take(size + 1)
            .Select(n => new InboxItem(n.Id, n.Message, n.Path, n.CreatedAtUtc, n.ReadAtUtc))
            .ToListAsync(ct);
        return new(unread, enabled, items.Take(size).ToList(), items.Count > size);
    }

    public async ValueTask<bool> Handle(MarkRead request, CancellationToken ct)
    {
        var rows = Mine().Where(n => n.ReadAtUtc == null);
        if (request.Id is Guid id)
        {
            rows = rows.Where(n => n.Id == id);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        return await rows.ExecuteUpdateAsync(u => u.SetProperty(n => n.ReadAtUtc, now), ct) > 0;
    }

    public async ValueTask<bool> Handle(SetOrderEmails request, CancellationToken ct)
    {
        var membership = await Membership().SingleAsync(ct);
        membership.OrderEmailsDisabled = !request.Enabled;
        if (!request.Enabled)
        {
            var pending = await Mine().Where(n => n.NextAttemptUtc != null).ToListAsync(ct);
            foreach (var row in pending)
            {
                row.NextAttemptUtc = null;
            }
        }

        await db.SaveChangesAsync(ct);
        return true;
    }
}
