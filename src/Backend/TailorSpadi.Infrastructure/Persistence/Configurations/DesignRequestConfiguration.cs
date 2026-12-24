using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class DesignRequestConfiguration : IEntityTypeConfiguration<DesignRequest>
{
    public void Configure(EntityTypeBuilder<DesignRequest> builder)
    {
        builder.ToTable("DesignRequests");
        builder.HasKey(row => row.Id);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(row => row.TenantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(row => new { row.TenantId, row.UserId, row.RequestId }).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.CreatedAtUtc });
        builder.Property(row => row.Revision).IsConcurrencyToken();
        builder.Property(row => row.DesignJson).HasColumnType("jsonb");
        builder.Property(row => row.QuotesJson).HasColumnType("jsonb");
    }
}
