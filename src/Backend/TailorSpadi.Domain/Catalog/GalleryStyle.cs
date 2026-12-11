namespace TailorSpadi.Domain.Catalog;

public sealed class GalleryStyle
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Alt { get; set; }
    public int Position { get; set; }
    public string? StarterFile { get; init; }
}
