using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class ShopOrderConfiguration : IEntityTypeConfiguration<ShopOrder>
{
    public void Configure(EntityTypeBuilder<ShopOrder> builder)
    {
        builder.ToTable("ShopOrders", table => table.HasCheckConstraint("CK_ShopOrders_Customer",
            "(\"UserId\" IS NULL) <> (\"WalkInId\" IS NULL)"));
        builder.Property(row => row.PreparationVersion).IsConcurrencyToken();
        builder.HasKey(order => order.Id);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(order => order.TenantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(order => new { order.TenantId, order.Number }).IsUnique();
        builder.HasIndex(order => new { order.TenantId, order.CreatedBy, order.RequestId }).IsUnique();
        builder.HasIndex(order => new { order.TenantId, order.SubmittedAtUtc });
        builder.HasIndex(order => new { order.TenantId, order.UserId, order.SubmittedAtUtc });
        builder.Property(order => order.ItemsJson).HasColumnType("jsonb");
        builder.Property(order => order.DeliveryFee).HasPrecision(20, 2);
        builder.Property(order => order.Total).HasPrecision(20, 2);
        builder.Property(order => order.Status).HasConversion<string>().IsConcurrencyToken();
    }
}
