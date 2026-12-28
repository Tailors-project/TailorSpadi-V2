using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Identity;

public sealed class StaffInvitation : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public string Email { get; init; } = "";
    public string NormalizedEmail { get; init; } = "";
    public string[] Roles { get; set; } = [];
    public string EmploymentType { get; set; } = "";
    public string Skills { get; set; } = "";
    public string Message { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateTime SentAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? AcceptedAtUtc { get; set; }
    public Guid LinkId { get; private set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public string? CodeHash { get; set; }
    public DateTime? CodeExpiresAtUtc { get; set; }
    public int Attempts { get; set; }

    public string State(DateTime now) => Status == "Pending" && ExpiresAtUtc <= now ? "Expired" : Status;

    public void Renew(DateTime now)
    {
        LinkId = Guid.NewGuid();
        SentAtUtc = now;
        ExpiresAtUtc = now.AddDays(7);
        CodeHash = null;
        CodeExpiresAtUtc = null;
        Attempts = 0;
        Revision = Guid.NewGuid();
    }
}
