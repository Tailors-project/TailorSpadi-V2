using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;
using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record Dashboard(string? Period, DateOnly? From, DateOnly? To, string? Detail) : IQuery<DashboardView>;
public sealed record DashboardRow(Guid? OrderId, string Label, DateOnly? Date, decimal? Amount = null);
public sealed record DashboardView(DateOnly From, DateOnly To, bool Tracking, bool Team,
    Dictionary<string, decimal> Figures, List<DashboardRow> Rows);

public sealed class DashboardHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time)
    : IQueryHandler<Dashboard, DashboardView>
{
    public async ValueTask<DashboardView> Handle(Dashboard request, CancellationToken ct)
    {
        Subscriptions.PlanUsage.Require(access.Plan, "Dashboard");
        Guid tenant = access.Require(ViewDashboard);
        DateOnly Local(DateTime date) => DateOnly.FromDateTime(time.ToLocalTime(date).DateTime);
        var today = Local(clock.GetUtcNow().UtcDateTime);
        var (from, to) = new ShopReport(request.Period, request.From, request.To).Dates(today);
        bool orders = access.Can(ViewOrders);
        bool workshop = access.Can(ViewWorkshop);
        bool financial = access.Can(ViewFinancialReports);
        bool tracking = (financial || access.Can(RecordPayments)) && await PaymentSettings.EnabledAsync(db, tenant, ct);
        var totals = new ReportTotals(from, to, time, financial && tracking);
        var figures = new Dictionary<string, decimal>();
        var rows = new List<DashboardRow>();
        var team = new Dictionary<Guid, string>();
        if (access.Can(AssignWork))
        {
            team = await (from job in db.StaffEmployments
                          join user in db.Users on job.UserId equals user.Id
                          where job.EndedAtUtc == null && job.OfferExpiresAtUtc == null
                          select new { job.Id, Name = user.FirstName + " " + user.LastName + " · " + job.StaffId })
                .ToDictionaryAsync(row => row.Id, row => row.Name, ct);
            if (team.Count > 0)
            {
                var owner = await db.Tenants.Where(shop => shop.Id == tenant).Select(shop => shop.CreatedByUserId).SingleAsync(ct);
                team[owner] = "Business owner";
                figures["unassigned"] = figures["workload"] = 0;
            }
            figures["blocked"] = 0;
        }
        if (orders)
        {
            figures["pending"] = figures["overdue"] = figures["accepted"] = figures["production"] = figures["completed"] = 0;
            figures["ready"] = figures["today"] = figures["collections"] = figures["deliveries"] = figures["fittings"] = 0;
        }
        if (financial)
        {
            figures["value"] = 0;
            if (tracking)
            {
                figures["received"] = figures["outstanding"] = figures["deposits"] = 0;
            }
        }

        bool recording = request.Detail == "record" && tracking && access.Can(RecordPayments);
        var source = db.Orders.AsNoTracking().Where(row => row.TenantId == tenant && row.DeclineReason == null)
            .Select(row => new
            {
                row.Id, row.Total, row.Number, row.Status, row.SubmittedAtUtc, row.ReviewedAtUtc, row.CompletionDates,
                row.ChangesJson, row.ItemsJson, row.WorkJson, row.Quantity,
                Customer = row.WalkInId ?? row.UserId!.Value, Payments = recording || financial && tracking ? row.PaymentsJson : null
            });

        await foreach (var order in source.AsAsyncEnumerable().WithCancellation(ct))
        {
            void Include(string key, string label, DateOnly? date, decimal? amount = null)
            {
                figures[key] = figures.GetValueOrDefault(key) + (amount ?? 1);
                if (request.Detail == key)
                {
                    rows.Add(new(orders ? order.Id : null, label, date, amount));
                }
            }

            if (order.Status == OrderStatus.Pending)
            {
                if (orders)
                {
                    Include("pending", order.Number, Local(order.SubmittedAtUtc));
                }
                continue;
            }
            if (order.ReviewedAtUtc is not DateTime accepted)
            {
                continue;
            }
            var line = totals.Add(order.Customer, accepted, order.ChangesJson, order.ItemsJson, order.Payments);
            if (line?.Value is decimal value)
            {
                if (orders)
                {
                    Include("accepted", order.Number, Local(accepted));
                }
                if (financial)
                {
                    Include("value", order.Number, Local(accepted), value);
                }
            }
            if (financial && tracking && line != null)
            {
                foreach (var receipt in line.Receipts)
                {
                    Include("received", order.Number + " · " + receipt.Method, Local(receipt.ReceivedAtUtc), receipt.Amount);
                }
                if (line.Outstanding > 0)
                {
                    Include("outstanding", order.Number, to, line.Outstanding);
                }
                if (line.Deposits > 0)
                {
                    Include("deposits", order.Number, to, line.Deposits);
                }
            }
            if (recording && order.Status == OrderStatus.Accepted)
            {
                var book = PaymentBook.Read(order.Payments, order.ChangesJson);
                if (book.Balance(order.Total).Outstanding > 0 ||
                    book.Alterations.Keys.Any(id => book.Balance(order.Total, id).Outstanding > 0))
                {
                    rows.Add(new(order.Id, order.Number, Local(accepted)));
                }
            }
            if (order.Status != OrderStatus.Accepted || !orders && !workshop)
            {
                continue;
            }
            var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
            var plan = order.WorkJson == null ? new WorkPlan() : JsonSerializer.Deserialize<WorkPlan>(order.WorkJson)!;
            if (orders)
            {
                foreach (var attempt in changes.Fulfillment.Attempts.Where(row => row.Status == "Dispatched" && row.Expected >= today))
                {
                    Include("deliveries", order.Number, attempt.Expected);
                }
            }
            bool producing = false;
            DateOnly? overdue = null;
            for (int index = 0; index < order.Quantity; index++)
            {
                if (changes.Cancelled.Contains(index) || changes.Fulfilled(index))
                {
                    continue;
                }
                string stage = changes.Stage(index);
                var due = order.CompletionDates[index];
                string number = $"{order.Number}-{index + 1:D2}";
                if (workshop)
                {
                    Include("stage:" + stage, number, due);
                }
                var steps = plan.Steps(index, stage);
                if (orders)
                {
                    if (stage != OrderChanges.Ready && due < today && (overdue == null || due < overdue))
                    {
                        overdue = due;
                    }
                    if (stage != OrderChanges.Ready && due == today)
                    {
                        Include("today", number, due);
                    }
                    if (stage == OrderChanges.Ready)
                    {
                        Include("ready", number, due);
                    }
                    else if (stage != OrderChanges.Stages[0])
                    {
                        producing = true;
                    }
                    if (stage == OrderChanges.Ready && changes.Fulfillment.Method == "Pickup")
                    {
                        Include("collections", number, due);
                    }
                }
                for (int i = 0; i < steps.Length; i++)
                {
                    var step = steps[i];
                    if (step.Result != null)
                    {
                        continue;
                    }
                    string name = WorkPlan.Stages[i];
                    string label = number + " · " + name;
                    var deadline = step.Deadline ?? due;
                    if (orders && name == "Fitting" && deadline >= today && (stage == name || step.Primary != null || step.Deadline != null))
                    {
                        Include("fittings", number, deadline);
                    }
                    if (!access.Can(AssignWork))
                    {
                        continue;
                    }
                    if (step.Blocked)
                    {
                        Include("blocked", label, deadline);
                    }
                    if (team.Count == 0)
                    {
                        continue;
                    }
                    if (step.Primary == null)
                    {
                        Include("unassigned", label, deadline);
                    }
                    else
                    {
                        figures["workload"]++;
                        if (request.Detail == "workload")
                        {
                            foreach (var person in WorkBoard.Participants(step))
                            {
                                rows.Add(new(orders ? order.Id : null, team.GetValueOrDefault(person) + " · " +
                                    (step.Primary == person ? "Primary" : "Assistant") + " · " + label, deadline));
                            }
                        }
                    }
                }
            }
            if (orders && producing)
            {
                Include("production", order.Number, Local(accepted));
            }
            if (orders && overdue != null)
            {
                Include("overdue", order.Number, overdue);
            }
            if (orders && changes.Progress(order.Quantity) == "Fulfilled")
            {
                var finished = changes.Fulfillment.Attempts.Where(row => row.Status is "Collected" or "Delivered")
                    .Select(row => row.ClosedAtUtc ?? row.AtUtc).DefaultIfEmpty().Max();
                if (finished >= totals.Start && finished < totals.End)
                {
                    Include("completed", order.Number, Local(finished));
                }
            }
        }
        return new(from, to, tracking, team.Count > 0, figures,
            request.Detail == "workload" ? rows.OrderBy(row => row.Label).ToList() : rows.OrderBy(row => row.Date).ToList());
    }
}
