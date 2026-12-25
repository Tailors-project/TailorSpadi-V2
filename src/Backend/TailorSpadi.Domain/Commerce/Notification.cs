using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Commerce;

// The inbox row doubles as the transactional outbox. Reading never changes delivery state.
public sealed class Notification : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public Guid RecipientId { get; init; }
    public bool Management { get; init; }
    public string EventKey { get; init; } = "";
    public string Message { get; init; } = "";
    public string Path { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime? BroadcastAtUtc { get; set; }
    public DateTime? NextAttemptUtc { get; set; }
    public int Attempts { get; set; }
    public DateTime? EmailedAtUtc { get; set; }
}
