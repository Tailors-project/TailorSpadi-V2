using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Commerce;

/// <summary>A tenant's cart belongs either to a signed-in user or to an opaque guest cookie.</summary>
public sealed class ShoppingCart : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid? UserId { get; set; }
    public string? GuestHash { get; set; }
    public long Revision { get; set; }
    public string LinesJson { get; set; } = "[]";
    public bool GuestConsumed { get; set; }
}
