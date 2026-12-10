using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Catalog;

public sealed class CatalogCategory : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public string Name { get; set; } = string.Empty;
    public bool Active { get; set; }
    public int SortOrder { get; set; }
}
