namespace TailorSpadi.Domain.Commerce;

/// <summary>Private to its global owner, independent of tenant membership.</summary>
public sealed class MeasurementProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Wearer { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public string HistoryJson { get; set; } = "[]";
    public string Unit { get; set; } = "cm";
    public string ValuesJson { get; set; } = "{}";
}
