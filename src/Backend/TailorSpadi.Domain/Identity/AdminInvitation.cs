namespace TailorSpadi.Domain.Identity;

public enum AdminRole { Super, Operations, Support, Subscription }

public sealed class AdminInvitation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Email { get; init; } = "";
    public string NormalizedEmail { get; init; } = "";
    public AdminRole Role { get; init; }
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
}
