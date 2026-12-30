namespace TailorSpadi.Domain.Identity;

// Kept separate so authentication never loads photograph bytes.
public sealed class PersonalProfile
{
    public Guid Id { get; init; }
    public byte[]? Photo { get; set; }
    public string? CodeHash { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public int Attempts { get; set; }
}
