using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Staff;

public sealed class LearnerManagement(IAppDbContext db, StaffAccess staff, CommerceAccess access, ICurrentUser current,
    IPublicUrlBuilder urls, IEmailSender mail, Time.BusinessTime time, TimeProvider clock)
{
    private sealed record Person(StaffEmployment Job, string Name, bool Active);

    private async Task<List<Person>> SupervisorsAsync(CancellationToken ct)
    {
        var people = await (from job in db.StaffEmployments.AsNoTracking()
                            join member in db.TenantMemberships on job.UserId equals member.UserId
                            join user in db.Users on job.UserId equals user.Id
                            where job.EndedAtUtc == null && job.EmploymentType != "Apprentice" && member.IsActive && user.IsActive
                            select new Person(job, user.FirstName + " " + user.LastName, true)).ToListAsync(ct);
        return people.Where(row => StaffRole.Effective(staff.Roles, row.Job).Contains(nameof(StaffPermission.SuperviseLearners))).ToList();
    }

    public async Task<object> ReadAsync(CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        var supervisors = await SupervisorsAsync(ct);
        var people = await (from job in db.StaffEmployments.AsNoTracking()
                            join user in db.Users on job.UserId equals user.Id
                            where job.TrainingJson != null || job.EmploymentType == "Apprentice"
                            orderby job.JoinedAtUtc descending
                            select new Person(job, user.FirstName + " " + user.LastName, job.EndedAtUtc == null)).ToListAsync(ct);
        var learners = new List<object>();
        foreach (var row in people)
        {
            var job = row.Job;
            var training = Training.Read(job, time);
            var supervisor = supervisors.Find(person => person.Job.Id == training.Supervisor);
            bool assigned = supervisor?.Job.UserId == access.UserId;
            bool self = job.UserId == access.UserId;
            if (!staff.Owner && (!row.Active || training.Status != "Active" || !(assigned || self)))
            {
                continue;
            }
            if (!staff.Owner)
            {
                training.Supervisor = null;
            }
            learners.Add(new
            {
                job.Id, job.StaffId, row.Name, job.Revision, training, self,
                supervisorName = supervisor?.Name ?? "Business owner",
                supervising = assigned || staff.Owner && supervisor == null,
                archived = !row.Active
            });
        }
        return new
        {
            learners, staff.Owner,
            supervisors = supervisors.Where(_ => staff.Owner).Select(row => new { row.Job.Id, row.Name, row.Job.StaffId })
        };
    }

    public async Task<bool> ChangeAsync(Guid id, TrainingChange input, CancellationToken ct)
    {
        await staff.LoadAsync(ct);
        var job = await db.StaffEmployments.SingleOrDefaultAsync(row => row.Id == id && row.EndedAtUtc == null
            && row.EmploymentType == "Apprentice", ct) ?? throw Missing();
        var training = Training.Read(job, time);
        var supervisors = await SupervisorsAsync(ct);
        var supervisor = supervisors.Find(row => row.Job.Id == training.Supervisor);
        bool supervising = supervisor == null ? staff.Owner : supervisor.Job.UserId == access.UserId;
        bool learner = job.UserId == access.UserId;
        if (!staff.Owner && !supervising && !learner)
        {
            throw Missing();
        }
        if (input.Revision != job.Revision)
        {
            throw ProblemException.Conflict("training_changed", "Training has changed. Refresh and try again.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var member = await MembershipAsync(job, ct);
        if (input.Action == "plan" && input.Supervisor != null && !supervisors.Any(row => row.Job.Id == input.Supervisor))
        {
            throw ProblemException.BadRequest("supervisor", "Choose an active supervisor with permission to supervise learners.");
        }
        training.Update(input, staff.Owner, supervising, learner, staff.Owner ? "Owner" : supervisor?.Name ?? "Learner", now, time);
        if (input.Action == "recommend")
        {
            await StaffMemberships.NotifyOwnerAsync(db, job.TenantId, $"Review training completion for {job.StaffId}.", now, ct);
        }
        if (input.Action == "release")
        {
            await ReleaseAsync(job, training, member, "Released", now, ct);
        }
        if (input.Action == "offer")
        {
            if (input.EmploymentType is not ("Contract" or "Full-time" or "Part-time"))
            {
                throw ProblemException.BadRequest("employment", "Choose a regular employment type.");
            }
            staff.CheckRoles(input.Roles ?? [], input.EmploymentType);
            training.Offer = new(input.EmploymentType, input.Roles!.Distinct().ToArray(), now, now.AddDays(7));
            await WorkBoard.ReleaseAsync(db, job, now, ct);
            member.IsActive = false;
            job.Grants = job.Restrictions = job.Roles = [];
            await StaffMemberships.RevokeAsync(db, member, now, ct);
        }

        training.Store(job);
        staff.Shop.Touch(now);
        db.Audit(clock, "training." + input.Action, access.UserId, job.TenantId, job.StaffId, job.Id);
        await StaffInvitations.SaveAsync(db, ct);
        if (input.Action != "offer")
        {
            return true;
        }
        var email = await db.Users.Where(user => user.Id == job.UserId).Select(user => user.Email).SingleAsync(ct);
        try
        {
            await mail.SendAsync(StaffMail.Offer(time, urls, staff.Shop, email, training.Offer!), ct);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    public async Task RespondAsync(Guid id, string decision, CancellationToken ct)
    {
        var actor = StaffMemberships.PlatformUser(current);
        var job = await db.StaffEmployments.IgnoreQueryFilters().SingleOrDefaultAsync(row =>
            row.Id == id && row.UserId == actor && row.EndedAtUtc == null && row.OfferExpiresAtUtc != null, ct) ?? throw Missing();
        var training = Training.Read(job, time);
        var offer = training.Offer!;
        var now = clock.GetUtcNow().UtcDateTime;
        var member = await MembershipAsync(job, ct);
        var shop = await db.Tenants.SingleAsync(row => row.Id == job.TenantId, ct);
        if (offer.ExpiresAtUtc <= now || decision == "decline")
        {
            await ReleaseAsync(job, training, member, offer.ExpiresAtUtc <= now ? "Expired" : "Declined", now, ct);
        }
        else if (decision == "accept")
        {
            if (shop.Status != TailorSpadi.Domain.Tenancy.TenantStatus.Active)
            {
                throw ProblemException.Conflict("unavailable", "The business is currently unavailable.");
            }
            if (!StaffRole.Valid(offer.Roles, offer.EmploymentType, StaffRole.Read(shop.StaffRolesJson)))
            {
                throw ProblemException.Conflict("roles", "The offered roles are unavailable. Contact the business owner.");
            }
            job.EmploymentType = offer.EmploymentType;
            job.Roles = offer.Roles;
            training.Outcome = "Accepted";
            training.EmployedAtUtc = now;
            member.IsActive = true;
            await StaffMemberships.RevokeAsync(db, member, now, ct);
        }
        else
        {
            throw Missing();
        }
        shop.Touch(now);
        await SaveOutcomeAsync(job, training, actor, now, ct);
        if (training.Outcome == "Expired")
        {
            throw ProblemException.Conflict("expired", "This offer expired. You have been released.");
        }
    }

    public async Task ExpireAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var jobs = await db.StaffEmployments.IgnoreQueryFilters().Where(row => row.OfferExpiresAtUtc <= now
            && row.EndedAtUtc == null).OrderBy(row => row.OfferExpiresAtUtc).Take(50).ToListAsync(ct);
        foreach (var job in jobs)
        {
            var training = Training.Read(job, time);
            await ReleaseAsync(job, training, await MembershipAsync(job, ct), "Expired", now, ct);
            await SaveOutcomeAsync(job, training, null, now, ct);
        }
    }

    private async Task SaveOutcomeAsync(StaffEmployment job, Training training, Guid? actor, DateTime now, CancellationToken ct)
    {
        training.Store(job);
        db.Audit(clock, "training." + training.Outcome, actor, job.TenantId, job.StaffId, job.Id);
        await StaffMemberships.NotifyOwnerAsync(db, job.TenantId, $"Employment offer for {job.StaffId}: {training.Outcome}.", now, ct);
        await StaffInvitations.SaveAsync(db, ct);
    }

    private Task<TenantMembership> MembershipAsync(StaffEmployment job, CancellationToken ct) =>
        db.TenantMemberships.IgnoreQueryFilters().SingleAsync(row => row.TenantId == job.TenantId
            && row.UserId == job.UserId && row.Role == TenantRole.TenantStaff, ct);

    private async Task ReleaseAsync(StaffEmployment job, Training training, TenantMembership member,
        string outcome, DateTime now, CancellationToken ct)
    {
        training.Outcome = outcome;
        await StaffMemberships.EndAsync(db, job, member, "Released", now, ct);
    }

    private static ProblemException Missing() => ProblemException.NotFound("training_missing", "Training or offer unavailable.");
}
