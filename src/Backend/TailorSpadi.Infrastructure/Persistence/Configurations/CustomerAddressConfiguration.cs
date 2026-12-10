using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("CustomerAddresses");
        builder.HasKey(address => address.Id);
        builder.Property(address => address.Label).HasMaxLength(80);
        builder.Property(address => address.Line1).HasMaxLength(240);
        builder.Property(address => address.City).HasMaxLength(100);
        builder.Property(address => address.State).HasMaxLength(100);
        builder.Property(address => address.Country).HasMaxLength(100);
        builder.HasOne<User>().WithMany().HasForeignKey(address => address.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
