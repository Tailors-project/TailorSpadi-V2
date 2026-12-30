using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record TaskDate(string Stage, DateOnly Previous, DateOnly Due);

public sealed partial class WorkBoard
{
    public async Task<List<TaskDate>> PreviewAsync(Guid id, int garment, DateOnly date, CancellationToken ct)
    {
        var tenant = access.Require(StaffPermission.EditOrders);
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.TenantId == tenant
            && row.Status == OrderStatus.Accepted, ct) ?? throw CommerceInput.NotFound();
        return Dates(order, WorkPlan.Read(order), garment, date);
    }

    private static List<TaskDate> Dates(ShopOrder order, WorkPlan plan, int garment, DateOnly date)
    {
        var result = new List<TaskDate>();
        if (plan.Garments.TryGetValue(garment, out var steps))
        {
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                DateOnly previous = step.Deadline ?? order.CompletionDates[garment];
                if (step.Result == null && previous != date && (step.Deadline == null || previous > date))
                {
                    result.Add(new(WorkPlan.Stages[i], previous, date));
                }
            }
        }
        return result;
    }

    internal async Task RescheduleAsync(ShopOrder order, int index, DateOnly due, bool confirmed, CancellationToken ct)
    {
        var plan = WorkPlan.Read(order);
        var changes = Dates(order, plan, index, due);
        if (changes.Count == 0)
        {
            return;
        }
        if (!confirmed)
        {
            throw Invalid("Review and confirm the affected task deadlines.");
        }
        foreach (var change in changes)
        {
            var step = plan.Garments[index][Array.IndexOf(WorkPlan.Stages, change.Stage)];
            if (step.Deadline != null)
            {
                step.Deadline = due;
            }
            await NotifyAsync(order, index, step, $"{change.Stage} due {due:yyyy-MM-dd}", ct);
        }
        plan.Store(order);
    }

    private async Task NotifyAsync(ShopOrder order, int index, WorkStep step, string text, CancellationToken ct)
    {
        if (step.Primary == null)
        {
            return;
        }
        var team = await TeamAsync(ct);
        foreach (var key in Participants(step))
        {
            if (team.TryGetValue(key, out var worker) && worker.Active)
            {
                Alert(order, worker.User, $"{order.Number}-{index + 1:D2} · {text}", clock.GetUtcNow().UtcDateTime);
            }
        }
    }

    private static void Reopen(WorkStep step, Dictionary<Guid, Worker> team, DateOnly due)
    {
        step.Result = null;
        if (step.Deadline > due)
        {
            step.Deadline = due;
        }
        if (step.Primary is Guid primary && !team.ContainsKey(primary))
        {
            step.Primary = null;
            step.Assistants.Clear();
        }
        step.Assistants.RemoveWhere(id => !team.ContainsKey(id));
    }

    // Keep the original workshop controls usable for partially staffed orders.
    internal async Task<string?> MoveAsync(ShopOrder order, int index, string from, string to, string reason, CancellationToken ct)
    {
        var plan = WorkPlan.Read(order);
        plan.Garments.TryGetValue(index, out var steps);
        int old = OrderChanges.Stages.TakeWhile(stage => stage != from).Count() - 1;
        int next = OrderChanges.Stages.TakeWhile(stage => stage != to).Count() - 1;
        if (old >= 0 && old < WorkPlan.Stages.Length && old < next && steps?[old].Result == null)
        {
            access.Require(from switch
            {
                "Fitting" => StaffPermission.ManageFittings,
                "Quality check" => StaffPermission.QualityChecks,
                _ => StaffPermission.ManageProduction
            });
        }
        if (steps == null)
        {
            return null;
        }
        var team = next < old ? await TeamAsync(ct) : null;
        if (steps.Take(next).Any(step => step.Request != null))
        {
            return "Resolve the reassignment request before completing this task.";
        }
        if (steps.Take(next).Any(step => step.Blocked))
        {
            return "Resolve blocking issues first.";
        }
        for (int i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            if (i < next && step.Result == null)
            {
                WorkPlan.Finish(step, order.CompletionDates[index], i == old ? "Completed" : "Skipped");
            }
            else if (next < old && i >= next)
            {
                Reopen(step, team!, order.CompletionDates[index]);
                step.Started = false;
                step.Overlap = false;
            }
            if (i == next)
            {
                if (step.Result != null)
                {
                    return "That stage is already completed.";
                }
                step.Started = true;
                await NotifyAsync(order, index, step, to + " available", ct);
            }
            if (i >= Math.Min(old, next) && i <= Math.Max(old, next))
            {
                step.History.Add(new(clock.GetUtcNow().UtcDateTime, access.UserId, "Management", from + " → " + to, reason));
            }
        }
        plan.Store(order);
        return null;
    }

    internal static async Task ReleaseAsync(IAppDbContext db, StaffEmployment job, DateTime now, CancellationToken ct)
    {
        var orders = await db.Orders.IgnoreQueryFilters().Where(order => order.TenantId == job.TenantId
            && order.Status == OrderStatus.Accepted && order.WorkJson != null && order.WorkJson.Contains(job.Id.ToString())).ToListAsync(ct);
        foreach (var order in orders)
        {
            var plan = WorkPlan.Read(order);
            bool changed = false;
            foreach (var step in plan.Garments.Values.SelectMany(steps => steps).Where(step => step.Result == null && step.Includes(job.Id)))
            {
                if (step.Primary == job.Id)
                {
                    step.Primary = null;
                    step.Assistants.Clear();
                }
                else
                {
                    step.Assistants.Remove(job.Id);
                }
                if (step.Primary == null || step.Request?.Requester == job.Id)
                {
                    step.Request = null;
                }
                step.History.Add(new(now, job.Id, job.StaffId, "Assignment ended", ""));
                changed = true;
            }
            if (changed)
            {
                plan.Store(order);
                order.PreparationVersion++;
            }
        }
    }
}
