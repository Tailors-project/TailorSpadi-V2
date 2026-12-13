namespace TailorSpadi.Domain.Catalog;

/// <summary>A platform-managed category available to every shop.</summary>
public sealed class PlatformCategory
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public int SortOrder { get; set; }
}
