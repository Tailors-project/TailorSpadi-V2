using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.UnitTests;

public sealed class CatalogStyleTests
{
    [Fact]
    public void PublishedVersionRemainsStableWhileTheTailorEditsAndDiscards()
    {
        DateTime now = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
        var style = new CatalogStyle { TenantId = Guid.NewGuid() };
        style.SaveDraft("original snapshot", "Linen shirt", null, now);
        style.Publish("linen-shirt", 18000m, true, now);
        int liveVersion = style.Version;

        style.SaveDraft("pending snapshot", "Silk shirt", null, now.AddSeconds(1));
        Assert.Equal("original snapshot", style.PublishedJson);
        Assert.Equal("Linen shirt", style.PublishedName);
        Assert.True(style.Version > liveVersion);

        int draftVersion = style.Version;
        style.DiscardDraft(now.AddSeconds(2));
        Assert.Equal(style.PublishedJson, style.DraftJson);
        Assert.Equal(style.PublishedName, style.DraftName);
        Assert.True(style.Version > draftVersion);
    }

    [Fact]
    public void UnpublishingPreservesTheDraftAndPermalinkForRepublication()
    {
        DateTime now = DateTime.UtcNow;
        var style = new CatalogStyle { TenantId = Guid.NewGuid() };
        style.SaveDraft("snapshot", "Linen shirt", null, now);
        style.Publish("linen-shirt", 18000m, true, now);

        style.Unpublish(now.AddMinutes(1));
        Assert.Null(style.PublishedJson);
        Assert.Null(style.PublishedPrice);
        Assert.False(style.Orderable);
        Assert.Equal("snapshot", style.DraftJson);

        style.Publish("different-proposed-slug", 20000m, true, now.AddMinutes(2));
        Assert.Equal("linen-shirt", style.Slug);
        Assert.Equal(style.DraftJson, style.PublishedJson);
        Assert.Equal(20000m, style.PublishedPrice);
        Assert.True(style.Orderable);
    }
}
