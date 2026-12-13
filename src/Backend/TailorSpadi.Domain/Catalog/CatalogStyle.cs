using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Domain.Catalog;

/// <summary>A private working copy and its explicitly published snapshot, with separate search projections.</summary>
public sealed class CatalogStyle : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TenantId { get; init; }
    public int Version { get; private set; } = 1;
    public string? Slug { get; private set; }
    public string DraftJson { get; private set; } = string.Empty;
    public string DraftName { get; private set; } = string.Empty;
    public Guid? DraftCategoryId { get; private set; }
    public Guid? DraftPlatformCategoryId { get; private set; }
    public string? PublishedJson { get; private set; }
    public string? PublishedName { get; private set; }
    public Guid? PublishedCategoryId { get; private set; }
    public Guid? PublishedPlatformCategoryId { get; private set; }
    public decimal? PublishedPrice { get; private set; }
    public bool Orderable { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public int? FeaturedOrder { get; private set; }

    public void SaveDraft(string snapshot, string name, Guid? categoryId, DateTime now, Guid? platformCategoryId = null)
    {
        DraftJson = snapshot;
        DraftName = name;
        DraftCategoryId = categoryId;
        DraftPlatformCategoryId = platformCategoryId;
        Touch(now);
    }

    public void Publish(string slug, decimal price, bool orderable, DateTime now)
    {
        Slug ??= slug;
        PublishedJson = DraftJson;
        PublishedName = DraftName;
        PublishedCategoryId = DraftCategoryId;
        PublishedPlatformCategoryId = DraftPlatformCategoryId;
        PublishedPrice = price;
        Orderable = orderable;
        PublishedAtUtc ??= now;
        Touch(now);
    }

    public void DiscardDraft(DateTime now)
    {
        if (PublishedJson is null)
        {
            throw new InvalidOperationException("Only a published style has a version to restore.");
        }

        SaveDraft(PublishedJson, PublishedName!, PublishedCategoryId, now, PublishedPlatformCategoryId);
    }

    public void Unpublish(DateTime now)
    {
        PublishedJson = null;
        PublishedName = null;
        PublishedCategoryId = null;
        PublishedPlatformCategoryId = null;
        PublishedPrice = null;
        PublishedAtUtc = null;
        Orderable = false;
        Touch(now);
    }

    public void SetFeaturedOrder(int? position, DateTime now)
    {
        FeaturedOrder = position;
        Touch(now);
    }

    private void Touch(DateTime now)
    {
        Version++;
        UpdatedAtUtc = now;
    }
}
