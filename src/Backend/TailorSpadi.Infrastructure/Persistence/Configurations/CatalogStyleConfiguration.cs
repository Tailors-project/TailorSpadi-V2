using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class CatalogStyleConfiguration : IEntityTypeConfiguration<CatalogStyle>
{
    public void Configure(EntityTypeBuilder<CatalogStyle> builder)
    {
        builder.HasKey(style => style.Id);
        builder.HasAlternateKey(style => new { style.TenantId, style.Id });
        builder.Property(style => style.Slug).HasMaxLength(100);
        builder.Property(style => style.DraftName).HasMaxLength(140);
        builder.Property(style => style.PublishedName).HasMaxLength(140);
        builder.Property(style => style.PublishedPrice).HasPrecision(14, 2);
        builder.Property(style => style.Version).IsConcurrencyToken();
        builder.HasIndex(style => new { style.TenantId, style.Slug }).IsUnique();
        builder.HasIndex(style => new { style.TenantId, style.PublishedAtUtc });
        builder.HasOne<PlatformCategory>().WithMany().HasForeignKey(style => style.DraftPlatformCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PlatformCategory>().WithMany().HasForeignKey(style => style.PublishedPlatformCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(style => style.TenantId);
        builder.HasOne<CatalogCategory>().WithMany()
            .HasForeignKey(style => new { style.TenantId, style.DraftCategoryId })
            .HasPrincipalKey(category => new { category.TenantId, category.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogCategory>().WithMany()
            .HasForeignKey(style => new { style.TenantId, style.PublishedCategoryId })
            .HasPrincipalKey(category => new { category.TenantId, category.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
