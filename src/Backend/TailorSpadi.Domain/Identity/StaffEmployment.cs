using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Identity;

/// <summary>One employment period. Returning employees keep their shop staff number.</summary>
public sealed class StaffEmployment : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public Guid UserId { get; init; }
    public string StaffId { get; init; } = "";
    public string[] Roles { get; set; } = [];
    public string[] Grants { get; set; } = [];
    public string[] Restrictions { get; set; } = [];
    public string EmploymentType { get; set; } = "";
    public string Skills { get; set; } = "";
    public string WorkPhone { get; set; } = "";
    public string EmergencyContact { get; set; } = "";
    public string InternalNotes { get; set; } = "";
    public DateTime JoinedAtUtc { get; init; }
    public DateTime? EndedAtUtc { get; set; }
    public string? ExitReason { get; set; }
    public long PhotoBytes { get; set; }
    public string? PhotoKey { get; set; }
    public string? TrainingJson { get; set; }
    public DateTime? OfferExpiresAtUtc { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
