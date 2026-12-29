using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Catalog;

public sealed class CatalogImage : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public long Bytes { get; init; }
    public Guid StyleId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public string StorageKey => $"styles/{TenantId:N}/{StyleId:N}/{Id:N}.webp";
}
