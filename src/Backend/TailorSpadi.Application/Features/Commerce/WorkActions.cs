using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;
using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed partial class WorkBoard
{
    private static readonly string[] Categories = ["Insufficient or damaged fabric", "Missing or incorrect measurements",
        "Unclear design instructions", "Equipment problems", "Customer clarification required", "Other"];

    private static ProblemException Invalid(string message = "This task action is unavailable.") =>
        ProblemException.BadRequest("work_action", message);

    public async Task<int> ChangeAsync(Guid id, WorkInput input, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewAssignedWork, AssignWork);
        var order = await db.Orders.SingleOrDefaultAsync(row => row.Id == id && row.TenantId == tenant
            && row.Status == OrderStatus.Accepted, ct) ?? throw CommerceInput.NotFound();
        if (input.Targets is not { Length: > 0 and <= 1000 } || input.Targets.Any(row => row == null ||
            row.Garment < 0 || row.Garment >= order.Quantity || !WorkPlan.Stages.Contains(row.Stage))
            || input.Targets.Distinct().Count() != input.Targets.Length ||
            input.Targets.Length > 1 && input.Action is not ("assign" or "assist" or "unassign" or "taskPriority" or "deadline"))
        {
            throw Invalid();
        }
        var team = await TeamAsync(ct);
        var me = team.Values.Single(row => row.User == access.UserId);
        var worker = team.GetValueOrDefault(input.Employee ?? Guid.Empty);
        var changes = OrderDocuments.Read(order);
        var plan = WorkPlan.Read(order);
        var view = OrderRequestsHandler.View(order, true);
        var now = clock.GetUtcNow().UtcDateTime;
        int count = 0;
        foreach (var target in input.Targets)
        {
            int index = target.Garment;
            var garment = view.Garments[index];
            var steps = plan.Steps(index, garment.Stage);
            int i = Array.IndexOf(WorkPlan.Stages, target.Stage);
            var step = steps[i];
            bool assigned = step.Includes(me.Id) && me.Eligible(target.Stage, step.Primary != me.Id);
            bool reporter = input.Action == "resolve" && step.Issues.Any(row => row.Id == input.Issue && row.Reporter == me.Id);
            if (!me.Manager && !assigned && !reporter)
            {
                throw CommerceInput.NotFound();
            }
            if (order.Revision != input.Revision)
            {
                throw ChangeOrderHandler.Outdated();
            }
            bool priority = input.Action is "orderPriority" or "garmentPriority" or "taskPriority";
            if (priority && input.Priority is not (null or "Normal" or "High" or "Urgent"))
            {
                throw Invalid();
            }
            if (garment.Cancelled || garment.Fulfilled || step.Result != null && input.Action is not ("orderPriority" or "garmentPriority" or "resolve"))
            {
                continue;
            }

            string note = CommerceInput.Text(input.Note, 500, "note", false);
            string Reason() => CommerceInput.Text(input.Note, 500, "note");
            string label = $"{garment.Number} · {target.Stage}";
            void Notify(IEnumerable<Guid> people, string text, bool management = false)
            {
                foreach (var key in people.Distinct())
                {
                    if (team.TryGetValue(key, out var person) && person.Active)
                    {
                        Alert(order, person.User, label + " · " + text, now, management);
                    }
                }
            }
            var managers = team.Values.Where(row => row.Manager).Select(row => row.Id);
            var previous = Participants(step).ToArray();
            var before = steps.Select((_, n) => WorkPlan.Waiting(steps, n)).ToArray();
            switch (input.Action)
            {
                case "assign" or "assist" when me.Manager && worker != null:
                    bool assist = input.Action == "assist";
                    if (!worker.Eligible(target.Stage, assist) || step.Primary == worker.Id ||
                        (assist ? step.Primary == null || !step.Assistants.Add(worker.Id) : step.Primary != null && !input.Replace))
                    {
                        continue;
                    }
                    if (!assist)
                    {
                        step.Primary = worker.Id;
                        step.Assistants.Remove(worker.Id);
                    }
                    note = worker.Name;
                    Notify([worker.Id], assist ? "Assigned as assistant" : "Assigned as primary");
                    break;
                case "unassign" when me.Manager:
                    if (input.Employee is Guid assistant)
                    {
                        if (!step.Assistants.Remove(assistant))
                        {
                            continue;
                        }
                        note = team.GetValueOrDefault(assistant)?.Name ?? "";
                    }
                    else
                    {
                        step.Primary = null;
                        step.Assistants.Clear();
                    }
                    break;
                case "decline" when me.Manager && step.Request != null:
                    note = Reason();
                    Notify([step.Request.Requester], "Reassignment declined · " + note);
                    step.Request = null;
                    break;
                case "request" when assigned && step.Request == null:
                    step.Request = new(me.Id, Reason());
                    Notify(managers, "Reassignment requested", true);
                    break;
                case "note" when assigned || me.Manager:
                    note = Reason();
                    break;
                case "issue" when assigned || me.Manager:
                    if (input.Category == null || !Categories.Contains(input.Category))
                    {
                        throw Invalid("Select an issue category.");
                    }
                    var photo = input.Photo == null ? null : OrderPhotos.Read(images, [input.Photo]).Single();
                    step.Issues.Add(new(Guid.NewGuid(), me.Id, input.Category, note, input.Blocking, photo));
                    note = input.Category + " · " + note;
                    Notify(managers, "Issue reported", true);
                    break;
                case "resolve" when me.Manager || reporter:
                    int issue = step.Issues.FindIndex(row => row.Id == input.Issue && row.Resolution == null);
                    if (issue < 0)
                    {
                        throw Invalid();
                    }
                    step.Issues[issue] = step.Issues[issue] with { Resolution = Reason() };
                    note = step.Issues[issue].Category + " · " + note;
                    Notify(previous.Append(step.Issues[issue].Reporter), "Issue resolved");
                    break;
                case "orderPriority" when me.Manager:
                    plan.Priority = input.Priority;
                    changes.Urgent = input.Priority == "Urgent";
                    note = input.Priority ?? "Inherit";
                    break;
                case "garmentPriority" when me.Manager:
                    plan.Priorities.Remove(index);
                    if (input.Priority != null)
                    {
                        plan.Priorities[index] = input.Priority;
                    }
                    note = input.Priority ?? "Inherit";
                    break;
                case "taskPriority" when me.Manager:
                    step.Priority = input.Priority;
                    note = input.Priority ?? "Inherit";
                    break;
                case "deadline" when me.Manager:
                    if (input.Deadline > garment.CompletionDate)
                    {
                        throw Invalid("A task cannot be due after the garment.");
                    }
                    step.Deadline = input.Deadline;
                    note = input.Deadline?.ToString("yyyy-MM-dd") ?? "Inherit";
                    Notify(previous, "Deadline updated");
                    break;
                case "overlap" when me.Manager && access.Can(SkipStages) && me.Manages(target.Stage) && before[i]:
                    step.Overlap = true;
                    break;
                case "start" or "complete" or "correct" when me.Manages(target.Stage) || assigned && step.Primary == me.Id:
                    var missing = Prerequisite(WorkshopHandler.Current(view, garment));
                    if (changes.Blocked(index) || missing != null || before[i] || step.Blocked)
                    {
                        throw Invalid(missing ?? "Clear the hold, previous stage or blocking issues first.");
                    }
                    if (input.Action == "correct")
                    {
                        if (target.Stage is not ("Fitting" or "Quality check"))
                        {
                            throw Invalid();
                        }
                        note = Reason();
                        for (int n = 1; n <= i; n++)
                        {
                            Reopen(steps[n], team, order.CompletionDates[index]);
                            steps[n].Started = n == 1;
                            steps[n].Overlap = false;
                        }
                        Notify(Participants(steps[1]), "Corrections required");
                    }
                    else if (input.Action == "complete")
                    {
                        if (step.Request != null)
                        {
                            throw Invalid("Resolve the reassignment request before completing this task.");
                        }
                        WorkPlan.Finish(step, order.CompletionDates[index], "Completed");
                    }
                    else if (!step.Started)
                    {
                        step.Started = true;
                    }
                    else
                    {
                        throw Invalid();
                    }
                    string visible = WorkPlan.VisibleStage(steps);
                    if (visible != garment.Stage)
                    {
                        changes.Production[index] = visible;
                        changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now, $"{garment.Stage} → {visible}", index, ""));
                    }
                    break;
                default:
                    throw ProblemException.Forbidden("work_denied", "You no longer have permission for this task action.");
            }

            foreach (var removed in previous.Except(Participants(step)))
            {
                Notify([removed], step.Request?.Requester == removed ? "Reassignment approved" : "Assignment ended");
                if (step.Request?.Requester == removed)
                {
                    step.Request = null;
                }
            }
            for (int n = 0; n < steps.Length; n++)
            {
                if (before[n] && !WorkPlan.Waiting(steps, n) && steps[n].Result == null)
                {
                    foreach (var key in Participants(steps[n]))
                    {
                        if (team.TryGetValue(key, out var person) && person.Active)
                        {
                            Alert(order, person.User, $"{garment.Number} · {WorkPlan.Stages[n]} available", now);
                        }
                    }
                }
            }
            step.History.Add(new(now, me.Id, me.Name, input.Action, note));
            db.Audit(clock, "work." + input.Action, access.UserId, tenant, label, order.Id);
            count++;
        }
        if (count == 0)
        {
            throw Invalid("No eligible unfinished tasks selected. Check permissions and existing assignments.");
        }
        if (input.Action is "assign" or "assist" && worker != null && worker.Id != staff.Shop.CreatedByUserId)
        {
            var job = await db.StaffEmployments.SingleAsync(row => row.Id == worker.Id, ct);
            if (job.EndedAtUtc != null || !await db.TenantMemberships.AnyAsync(row => row.UserId == job.UserId && row.IsActive, ct))
            {
                throw Invalid("Choose an active employee.");
            }
            job.Revision = Guid.NewGuid();
        }
        plan.Store(order);
        // Task activity is private. Only publish an actual tracking or order urgency change.
        if (input.Action is "orderPriority" or "start" or "complete" or "correct")
        {
            order.ChangesJson = JsonSerializer.Serialize(changes);
        }
        order.PreparationVersion++;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ChangeOrderHandler.Outdated();
        }
        return count;
    }

    internal static IEnumerable<Guid> Participants(WorkStep step) => step.Primary is Guid primary
        ? step.Assistants.Append(primary) : step.Assistants;

    private void Alert(ShopOrder order, Guid recipient, string message, DateTime now, bool management = false) =>
        db.Notifications.Add(new Notification
        {
            TenantId = order.TenantId, RecipientId = recipient, EventKey = "work-" + Guid.NewGuid(),
            Path = management ? "/backoffice/tasks?all=1" : "/backoffice/tasks", Message = message, CreatedAtUtc = now
        });
}
