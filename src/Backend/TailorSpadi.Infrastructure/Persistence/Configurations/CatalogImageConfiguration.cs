using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class CatalogImageConfiguration : IEntityTypeConfiguration<CatalogImage>
{
    public void Configure(EntityTypeBuilder<CatalogImage> builder)
    {
        builder.HasKey(image => image.Id);
        builder.Ignore(image => image.StorageKey);
        builder.HasOne<CatalogStyle>().WithMany().HasForeignKey(image => new { image.TenantId, image.StyleId })
            .HasPrincipalKey(style => new { style.TenantId, style.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
