using System.Text.Json;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Staff;

public sealed record TrainingTask(Guid Id, string Title, string Status, string? Feedback = null);
public sealed record TrainingNote(DateTime AtUtc, string Author, string Text);
public sealed record EmploymentOffer(string EmploymentType, string[] Roles, DateTime OfferedAtUtc, DateTime ExpiresAtUtc);
public sealed record TrainingChange(Guid Revision, string Action, Guid? Supervisor = null, DateOnly? Start = null,
    DateOnly? Expected = null, string? Specialization = null, string? Skills = null, string? Text = null,
    Guid? TaskId = null, string? EmploymentType = null, string[]? Roles = null);

public sealed class Training
{
    public Guid? Supervisor { get; set; }
    public DateOnly Start { get; set; }
    public DateOnly? Expected { get; set; }
    public string Status { get; set; } = "Active";
    public string Specialization { get; set; } = "";
    public string Skills { get; set; } = "";
    public List<TrainingTask> Tasks { get; set; } = [];
    public List<TrainingNote> Notes { get; set; } = [];
    public string? Recommendation { get; set; }
    public string? Assessment { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public EmploymentOffer? Offer { get; set; }
    public string? Outcome { get; set; }
    public DateTime? EmployedAtUtc { get; set; }

    public static Training Read(StaffEmployment job, Time.BusinessTime? time = null) => job.TrainingJson == null
        ? new() { Start = DateOnly.FromDateTime(time?.ToLocalTime(job.JoinedAtUtc).DateTime ?? job.JoinedAtUtc), Specialization = job.Skills }
        : JsonSerializer.Deserialize<Training>(job.TrainingJson)!;

    public void Store(StaffEmployment job)
    {
        job.TrainingJson = JsonSerializer.Serialize(this);
        job.OfferExpiresAtUtc = Outcome == null ? Offer?.ExpiresAtUtc : null;
        job.Revision = Guid.NewGuid();
    }

    public void Update(TrainingChange input, bool owner, bool supervisor, bool learner, string author, DateTime now, Time.BusinessTime time)
    {
        string Note() => CommerceInput.Text(input.Text, 500, "feedback or assessment");
        void Record(string text) => Notes.Add(new(now, author, text));
        var task = Tasks.FindIndex(row => row.Id == input.TaskId);
        bool active = Status == "Active";
        switch (input.Action)
        {
            case "plan" when owner && Status is "Active" or "Suspended":
                if (input.Start == null || input.Expected == null || input.Expected < input.Start)
                {
                    throw ProblemException.BadRequest("dates", "Choose a start date and a completion date on or after it.");
                }
                if (Recommendation != null && (Supervisor != input.Supervisor || Expected != input.Expected || Start != input.Start))
                {
                    Record("Recommendation superseded by a new training plan. " + Recommendation);
                    Recommendation = null;
                }
                Supervisor = input.Supervisor;
                Start = input.Start.Value;
                Expected = input.Expected;
                Specialization = CommerceInput.Text(input.Specialization, 160, "specialization");
                break;
            case "task" when supervisor && active:
                Tasks.Add(new(Guid.NewGuid(), CommerceInput.Text(input.Text, 160, "task"), "Assigned"));
                break;
            case "submit" when learner && active && task >= 0 && Tasks[task].Status is "Assigned" or "Returned":
                Tasks[task] = Tasks[task] with { Status = "Submitted" };
                break;
            case "review" or "redo" when supervisor && active && task >= 0 && Tasks[task].Status == "Submitted":
                Tasks[task] = Tasks[task] with { Status = input.Action == "review" ? "Reviewed" : "Returned", Feedback = Note() };
                Record(Tasks[task].Title + " — " + Tasks[task].Feedback);
                break;
            case "progress" when supervisor && active:
                Skills = CommerceInput.Text(input.Skills, 500, "acquired skills");
                Record(Note());
                break;
            case "recommend" when supervisor && !owner && active && Recommendation == null && Expected != null:
                Recommendation = Note();
                Record("Recommended completion. " + Recommendation);
                break;
            case "return" or "extend" when owner && active && Recommendation != null:
                if (input.Action == "extend")
                {
                    if (input.Expected == null || input.Expected <= Expected)
                    {
                        throw ProblemException.BadRequest("dates", "Choose a later completion date.");
                    }
                    Expected = input.Expected;
                }
                Record((input.Action == "extend" ? $"Extended to {Expected:yyyy-MM-dd}. " : "Returned. ") + Note());
                Recommendation = null;
                break;
            case "release" or "offer" when owner && active && Expected != null && (supervisor || Recommendation != null):
                if (Start > DateOnly.FromDateTime(time.ToLocalTime(now).DateTime))
                {
                    throw ProblemException.BadRequest("dates", "Training has not started yet.");
                }
                Assessment = Note();
                Skills = CommerceInput.Text(input.Skills, 500, "acquired skills");
                Status = "Completed";
                CompletedAtUtc = now;
                break;
            default:
                throw ProblemException.Forbidden("training_action", "This training action is unavailable.");
        }
    }
}
