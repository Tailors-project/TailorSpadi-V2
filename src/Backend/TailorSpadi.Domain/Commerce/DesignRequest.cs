using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Commerce;

public sealed class DesignRequest : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public Guid UserId { get; init; }
    public Guid RequestId { get; init; }
    public string CustomerName { get; init; } = "";
    public string Name { get; init; } = "";
    public string DesignJson { get; init; } = "{}";
    public DateOnly? PreferredDate { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public int Revision { get; set; } = 1;
    public long PhotoBytes { get; set; }
    public DateTime? FirstQuotedAtUtc { get; set; }
    public string QuotesJson { get; set; } = "[]";
    public Guid? OrderId { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? RespondedAtUtc { get; set; }
}
