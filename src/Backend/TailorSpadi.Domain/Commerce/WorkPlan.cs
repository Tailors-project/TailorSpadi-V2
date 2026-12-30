using System.Text.Json;

namespace TailorSpadi.Domain.Commerce;

public sealed record WorkIssue(Guid Id, Guid Reporter, string Category, string Description, bool Blocking,
    string? Photo, string? Resolution = null);
public sealed record WorkEntry(DateTime AtUtc, Guid Actor, string Name, string Action, string Note);
public sealed record Reassignment(Guid Requester, string Reason);

public sealed class WorkStep
{
    public Guid? Primary { get; set; }
    public HashSet<Guid> Assistants { get; init; } = [];
    public List<WorkEntry> History { get; init; } = [];
    public List<WorkIssue> Issues { get; init; } = [];
    public Reassignment? Request { get; set; }
    public string? Priority { get; set; }
    public DateOnly? Deadline { get; set; }
    public string? Result { get; set; }
    public bool Started { get; set; }
    public bool Overlap { get; set; }
    public bool Blocked => Issues.Any(issue => issue.Blocking && issue.Resolution == null);
    public bool Includes(Guid id) => Primary == id || Assistants.Contains(id);
}

// One order revision protects both customer progress and the private assignment plan.
public sealed class WorkPlan
{
    public static readonly string[] Stages = OrderChanges.Stages.Skip(1).Take(5).ToArray();
    public Dictionary<int, WorkStep[]> Garments { get; init; } = [];
    public Dictionary<int, string> Priorities { get; init; } = [];
    public string? Priority { get; set; }

    public static WorkPlan Read(ShopOrder order) =>
        order.WorkJson == null ? new() : JsonSerializer.Deserialize<WorkPlan>(order.WorkJson)!;

    public void Store(ShopOrder order) => order.WorkJson = JsonSerializer.Serialize(this);

    public WorkStep[] Steps(int index, string current)
    {
        if (!Garments.TryGetValue(index, out var steps))
        {
            int position = OrderChanges.Stages.TakeWhile(stage => stage != current).Count();
            steps = Stages.Select((stage, i) => new WorkStep
            {
                Started = current == stage,
                Result = i + 1 < position ? "Completed" : null
            }).ToArray();
            Garments[index] = steps;
        }
        return steps;
    }

    public static bool Waiting(WorkStep[] steps, int position) =>
        !steps[position].Overlap && steps.Take(position).Any(step => step.Result == null);

    public static string VisibleStage(WorkStep[] steps)
    {
        int first = Array.FindIndex(steps, step => step.Result == null);
        if (first < 0)
        {
            return Stages[^1];
        }
        return first == 0 && !steps[0].Started ? OrderChanges.Stages[0] : Stages[first];
    }

    public static void Finish(WorkStep step, DateOnly due, string result)
    {
        step.Result = result;
        step.Deadline ??= due;
        step.Request = null;
    }
}
