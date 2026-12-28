using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record WorkshopQuery(string? Search, string? Stage, string? Reminder, DateOnly? Date,
    bool? Urgent, bool? Archived, int? Page, bool? Owing = null) : IQuery<WorkshopPage>;
public sealed record WorkshopRow(Guid OrderId, string Number, string Name, string Customer, string Wearer,
    string Stage, DateOnly? Due, string? Reminder, string? Blocker, bool Urgent);
public sealed record WorkshopPage(List<WorkshopRow> Rows, int UrgentOrders, Dictionary<string, int> Reminders, bool Tracking);

public sealed class WorkshopQueueHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time)
    : IQueryHandler<WorkshopQuery, WorkshopPage>
{
    public async ValueTask<WorkshopPage> Handle(WorkshopQuery request, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewWorkshop);
        var today = DateOnly.FromDateTime(time.ToLocalTime(clock.GetUtcNow().UtcDateTime).DateTime);
        int page = request.Page ?? 1;
        if (page is < 1 or > 1_000_000 || request.Search?.Length > 160)
        {
            throw ProblemException.BadRequest("invalid_filter", "Check the page and shorten your search.");
        }

        bool tracking = access.Can(ViewBalances) && await PaymentSettings.EnabledAsync(db, tenant, ct);
        bool contacts = access.Can(ViewCustomers);
        var rows = new List<WorkshopRow>();
        var reminders = new Dictionary<string, int>();
        int urgent = 0;
        int skip = (page - 1) * 20;
        string search = request.Search?.Trim() ?? "";
        var orders = db.Orders.AsNoTracking().Where(order => order.TenantId == tenant);
        if (request.Archived != true)
        {
            orders = orders.Where(order => order.Status == OrderStatus.Accepted || order.Status == OrderStatus.Pending);
        }

        // Stream snapshots so the response retains only the requested page, never the shop's photos.
        await foreach (var order in orders.OrderByDescending(row => row.SubmittedAtUtc).ThenBy(row => row.Id)
            .AsAsyncEnumerable().WithCancellation(ct))
        {
            var view = OrderRequestsHandler.View(order, true);
            var book = tracking && request.Owing == true ? PaymentBook.Read(order) : null;
            bool active = order.Status == OrderStatus.Pending || order.Status == OrderStatus.Accepted && view.Progress != "Fulfilled";
            if (view.Urgent && (active || view.Alterations.Any(row => row.Active)))
            {
                urgent++;
            }

            for (int index = 0; index < view.Garments.Count; index++)
            {
                var garment = view.Garments[index];
                var current = WorkshopHandler.Current(view, garment);
                string stage = garment.Cancelled ? "Cancelled" : order.Status == OrderStatus.Accepted ? garment.Stage : view.Order.Status;
                bool working = active && !garment.Cancelled && !garment.Fulfilled;
                var dispatch = view.Fulfillment.Attempts.Find(row => row.Away && row.Garments.Contains(index));
                string? blocker = garment.OnHold ? "Cancellation requested" :
                    dispatch != null ? dispatch.Status == "Failed" ? "Delivery failed" : "In transit" :
                    WorkshopHandler.Missing(current) ? "Measurements pending" :
                    current.FabricProvider == "undecided" ? "Confirm fabric provider" :
                    current.FabricProvider == "customer" && current.ReceivedAtUtc == null ? "Awaiting fabric" : null;
                Include(working, view.Items[garment.ItemIndex].Name, stage, garment.CompletionDate, working ? blocker : null);
                foreach (var alteration in view.Alterations.Where(row => row.Garment == index))
                {
                    Include(alteration.Active, "Alteration · " + alteration.Work, "Alteration · " + alteration.Status, alteration.Due, null, alteration.Id);
                }

                void Include(bool open, string name, string status, DateOnly? due, string? warning, Guid? alterationId = null)
                {
                    if (open == (request.Archived == true))
                    {
                        return;
                    }

                    string? reminder = open && status != OrderChanges.Ready && due.HasValue
                        ? Bucket(due.Value.DayNumber - today.DayNumber) : null;
                    if (reminder != null)
                    {
                        reminders[reminder] = reminders.GetValueOrDefault(reminder) + 1;
                    }

                    if (book != null && (order.CompletionDates.Length == 0
                        || alterationId.HasValue && !book.Alterations.ContainsKey(alterationId.Value)
                        || book.Balance(order.Total, alterationId).Outstanding == 0))
                    {
                        return;
                    }

                    if (rows.Count >= 21 || request.Urgent == true && !view.Urgent
                        || request.Stage != null && request.Stage != status && !(request.Stage == "Alterations" && status.StartsWith("Alteration · ", StringComparison.Ordinal))
                        || request.Reminder != null && request.Reminder != reminder || request.Date.HasValue && request.Date != due
                        || search.Length > 0 && !new[] { garment.Number, order.CustomerName, contacts ? order.Phone : "", current.Wearer }
                            .Any(value => value.Contains(search, StringComparison.OrdinalIgnoreCase)) || skip-- > 0)
                    {
                        return;
                    }

                    rows.Add(new(order.Id, garment.Number, name, order.CustomerName, current.Wearer, status, due, reminder, warning, view.Urgent));
                }
            }
        }

        return new(rows, urgent, reminders, tracking);
    }

    private static string? Bucket(int days) => days switch
    {
        < 0 => "Overdue",
        0 => "Today",
        1 => "Tomorrow",
        <= 7 => "Upcoming",
        _ => null
    };
}
