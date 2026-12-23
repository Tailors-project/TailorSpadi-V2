using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Catalog;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class PlatformCategoryConfiguration : IEntityTypeConfiguration<PlatformCategory>
{
    public void Configure(EntityTypeBuilder<PlatformCategory> builder)
    {
        builder.Property(category => category.Name).HasMaxLength(80);
        builder.HasIndex(category => category.Name).IsUnique();
    }
}
