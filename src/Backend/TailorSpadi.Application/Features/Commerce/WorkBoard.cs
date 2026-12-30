using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record WorkTarget(int Garment, string Stage);
public sealed record WorkInput(int Revision, WorkTarget[] Targets, string Action, Guid? Employee = null,
    bool Replace = false, string? Note = null, string? Category = null, bool Blocking = false,
    string? Photo = null, Guid? Issue = null, DateOnly? Deadline = null, string? Priority = null);

public sealed partial class WorkBoard(IAppDbContext db, CommerceAccess access, StaffAccess staff, TimeProvider clock,
    BusinessTime time, IImageProcessor images)
{
    private sealed record Worker(Guid Id, Guid User, string Name, string[] Roles, string Skills, bool Active, string[] Actions)
    {
        public bool Manager => Active && Actions.Contains(nameof(AssignWork));
        public bool Manages(string stage) => Manager && Actions.Contains(stage switch
        {
            "Fitting" => nameof(ManageFittings),
            "Quality check" => nameof(QualityChecks),
            _ => nameof(ManageProduction)
        });

        public bool Eligible(string stage, bool assistant = false)
        {
            if (!Active || !Actions.Contains(nameof(ViewAssignedWork)) && !Manager)
            {
                return false;
            }
            return stage switch
            {
                "Cutting" => Actions.Contains(nameof(UpdateCutting)) || Actions.Contains(nameof(ManageProduction)),
                "Sewing" => Actions.Contains(nameof(UpdateSewing)) || Actions.Contains(nameof(ManageProduction)),
                "Finishing" => Actions.Contains(nameof(UpdateFinishing)) || Actions.Contains(nameof(ManageProduction)),
                "Fitting" => Actions.Contains(nameof(ManageAssignedFittings)) || Actions.Contains(nameof(ManageFittings)),
                "Quality check" => Actions.Contains(nameof(QualityChecks)),
                _ => false
            } || assistant && Roles.Contains("Learner") && stage is "Cutting" or "Sewing" or "Finishing";
        }
    }

    private async Task<Dictionary<Guid, Worker>> TeamAsync(CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        var terms = await PlanUsage.Current(db, staff.Shop.Id, clock.GetUtcNow().UtcDateTime, ct);
        PlanUsage.Require(terms, "Assignments");
        PlanUsage.Require(terms, "Production");
        var jobs = await (from job in db.StaffEmployments.AsNoTracking()
                          join member in db.TenantMemberships on job.UserId equals member.UserId
                          join user in db.Users on job.UserId equals user.Id
                          where job.EndedAtUtc == null
                          select new { Job = job, Name = user.FirstName + " " + user.LastName, Active = member.IsActive && user.IsActive }).ToListAsync(ct);
        var team = jobs.ToDictionary(row => row.Job.Id, row =>
            new Worker(row.Job.Id, row.Job.UserId, row.Name, row.Job.Roles, row.Job.Skills, row.Active, PlanUsage.Allowed(StaffRole.Effective(staff.Roles, row.Job), terms)));
        var owner = staff.Shop.CreatedByUserId;
        team[owner] = new(owner, owner, "Business owner", ["Owner"], "", true, PlanUsage.Allowed(Enum.GetNames<StaffPermission>(), terms));
        return team;
    }

    public async Task<object> ReadAsync(bool all, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewAssignedWork, AssignWork);
        if (all)
        {
            access.Require(AssignWork);
        }
        var team = await TeamAsync(ct);
        var me = team.Values.Single(person => person.User == access.UserId);
        var today = DateOnly.FromDateTime(time.ToLocalTime(clock.GetUtcNow().UtcDateTime).DateTime);
        var tasks = new List<object>();
        var reports = new List<object>();
        var current = new HashSet<Guid>();
        var garments = new Dictionary<string, object>();
        var orders = db.Orders.AsNoTracking().Where(order => order.TenantId == tenant && order.Status == OrderStatus.Accepted
            && (all || order.WorkJson != null)).OrderByDescending(order => order.SubmittedAtUtc);
        await foreach (var order in orders.AsAsyncEnumerable().WithCancellation(ct))
        {
            var plan = WorkPlan.Read(order);
            var changes = OrderDocuments.Read(order);
            var view = OrderRequestsHandler.View(order, true);
            for (int index = 0; index < order.Quantity; index++)
            {
                var garment = view.Garments[index];
                if (garment.Cancelled || garment.Fulfilled && !plan.Garments.ContainsKey(index))
                {
                    continue;
                }
                var steps = plan.Steps(index, garment.Stage);
                var prep = WorkshopHandler.Current(view, garment);
                var line = view.Items[garment.ItemIndex];
                for (int i = 0; i < steps.Length; i++)
                {
                    var step = steps[i];
                    string stage = WorkPlan.Stages[i];
                    bool primary = step.Primary == me.Id;
                    bool assigned = step.Includes(me.Id) && me.Eligible(stage, !primary);
                    if (!all && !assigned)
                    {
                        foreach (var issue in step.Issues.Where(issue => issue.Reporter == me.Id && issue.Resolution == null))
                        {
                            reports.Add(new { orderId = order.Id, order.Revision, garment = index, garment.Number,
                                stage, issue.Id, issue.Category, issue.Description });
                        }
                        continue;
                    }
                    if (!garments.ContainsKey(garment.Number))
                    {
                        garments[garment.Number] = new
                        {
                            line.Name, line.Options, line.Photos, garment.CompletionDate,
                            instructions = garment.Instructions ?? line.Instructions, prep.Measurements, prep.Unit,
                            prep.MeasurementGuide, prep.FabricProvider, prep.Fabric, prep.ReceivedAtUtc,
                            photo = line.CoverId is Guid cover ? changes.Covers.GetValueOrDefault(cover) : line.Photos?.FirstOrDefault(),
                            orderPriority = plan.Priority ?? (changes.Urgent ? "Urgent" : null),
                            garmentPriority = plan.Priorities.GetValueOrDefault(index)
                        };
                    }
                    string? hold = changes.Blocked(index) ? "On hold" : Prerequisite(prep);
                    string status = step.Result ?? (step.Blocked ? "Blocked" : hold ??
                        (WorkPlan.Waiting(steps, i) ? "Waiting for previous stage" : step.Started ? "In progress" : "Available"));
                    string priority = step.Priority ?? plan.Priorities.GetValueOrDefault(index) ?? plan.Priority ?? (changes.Urgent ? "Urgent" : "Normal");
                    current.UnionWith(Participants(step));
                    tasks.Add(new
                    {
                        orderId = order.Id, orderNumber = order.Number, order.Revision, garment.Number, garment = index, stage,
                        due = step.Deadline ?? garment.CompletionDate, step.Deadline, status, priority, taskPriority = step.Priority,
                        responsibility = !assigned ? null : primary ? "Primary" : "Assistant",
                        primary = all ? step.Primary : null, assistants = all ? step.Assistants : null,
                        step.Overlap, step.Started, step.Result, step.History,
                        canRequest = assigned && step.Request == null,
                        request = all || step.Request?.Requester == me.Id ? step.Request : null,
                        issues = step.Issues.Select(issue => new
                        {
                            issue.Id, issue.Category, issue.Description, issue.Blocking, issue.Photo, issue.Resolution,
                            canResolve = all || issue.Reporter == me.Id
                        }),
                        canComplete = primary && assigned || all && me.Manages(stage),
                        canOverlap = all && access.Can(SkipStages) && me.Manages(stage)
                    });
                }
            }
        }
        return new
        {
            today, tasks, garments, reports,
            people = team.Values.Where(person => all && (current.Contains(person.Id)
                || WorkPlan.Stages.Any(stage => person.Eligible(stage, true)))).Select(person => new
            {
                person.Id, person.Name, person.Active,
                roles = person.Active ? person.Roles : [], skills = person.Active ? person.Skills : "",
                stages = WorkPlan.Stages.Where(stage => person.Eligible(stage)),
                assists = WorkPlan.Stages.Where(stage => person.Eligible(stage, true))
            })
        };
    }

    private static string? Prerequisite(Preparation prep) =>
        WorkshopHandler.Missing(prep) ? "Measurements needed" :
        prep.FabricProvider is not ("customer" or "tailor") ? "Confirm fabric provider" :
        prep.FabricProvider == "customer" && prep.ReceivedAtUtc == null ? "Awaiting fabric" : null;
}
