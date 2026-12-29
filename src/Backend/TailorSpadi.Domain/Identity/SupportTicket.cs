namespace TailorSpadi.Domain.Identity;

public sealed class SupportTicket
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Reference { get; init; } = "TS-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public Guid? TenantId { get; init; }
    public string Contact { get; init; } = "";
    public string Email { get; init; } = "";
    public string Business { get; init; } = "";
    public string Category { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Status { get; set; } = "Open";
    public string Conversation { get; set; } = "[]";
    public byte[][] Screenshots { get; init; } = [];
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public string? TokenHash { get; set; }
    public DateTime? TokenExpiresAtUtc { get; set; }
    public bool AwaitingSupport { get; set; } = true;
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class SupportGrant
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public Guid AdministratorId { get; init; }
    public string Reason { get; init; } = "";
    public string[] Areas { get; set; } = [];
    public DateTime RequestedAtUtc { get; init; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();

    public string Status(DateTime now) => ClosedAtUtc != null ? ApprovedAtUtc == null ? "Declined" : "Revoked"
        : ExpiresAtUtc == null ? "Pending" : ExpiresAtUtc <= now ? "Expired" : "Active";
}
