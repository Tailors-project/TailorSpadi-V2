using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class WalkInCustomerConfiguration : IEntityTypeConfiguration<WalkInCustomer>
{
    public void Configure(EntityTypeBuilder<WalkInCustomer> builder)
    {
        builder.ToTable("WalkInCustomers");
        builder.Property(row => row.WearersJson).IsConcurrencyToken();
        builder.Property(row => row.ConfirmedAtUtc).IsConcurrencyToken();
        builder.HasKey(customer => customer.Id);
        builder.Property(customer => customer.Name).HasMaxLength(160);
        builder.Property(customer => customer.Phone).HasMaxLength(30);
        builder.Property(customer => customer.Email).HasMaxLength(254);
        builder.Property(customer => customer.Unit).HasMaxLength(2);
        builder.Property(customer => customer.MeasurementsJson).HasColumnType("jsonb");
        builder.HasIndex(customer => new { customer.TenantId, customer.Name });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(customer => customer.TenantId).OnDelete(DeleteBehavior.Cascade);
    }
}
