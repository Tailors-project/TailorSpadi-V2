using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Commerce;

/// <summary>A business contact, with no account or sign-in privileges.</summary>
public sealed class WalkInCustomer : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string WearersJson { get; set; } = "[]";
    public DateTime? ConfirmedAtUtc { get; set; }
    public string HistoryJson { get; set; } = "[]";
    public string Unit { get; set; } = "cm";
    public string MeasurementsJson { get; set; } = "{}";
}
