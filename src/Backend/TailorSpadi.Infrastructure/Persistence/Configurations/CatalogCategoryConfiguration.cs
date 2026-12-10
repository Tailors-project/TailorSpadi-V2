using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class CatalogCategoryConfiguration : IEntityTypeConfiguration<CatalogCategory>
{
    public void Configure(EntityTypeBuilder<CatalogCategory> builder)
    {
        builder.HasKey(category => category.Id);
        builder.HasAlternateKey(category => new { category.TenantId, category.Id });
        builder.Property(category => category.Name).HasMaxLength(80);
        builder.HasIndex(category => new { category.TenantId, category.Name }).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(category => category.TenantId);
    }
}
