using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class ShoppingCartConfiguration : IEntityTypeConfiguration<ShoppingCart>
{
    public void Configure(EntityTypeBuilder<ShoppingCart> builder)
    {
        builder.ToTable("ShoppingCarts", table => table.HasCheckConstraint("CK_ShoppingCarts_Owner", "(\"UserId\" IS NULL) <> (\"GuestHash\" IS NULL)"));
        builder.HasKey(cart => cart.Id);
        builder.Property(cart => cart.GuestHash).HasMaxLength(64);
        builder.Property(cart => cart.LinesJson).HasColumnType("jsonb");
        builder.Property(cart => cart.Revision).IsConcurrencyToken();
        builder.HasIndex(cart => new { cart.TenantId, cart.UserId }).IsUnique();
        builder.HasIndex(cart => new { cart.TenantId, cart.GuestHash }).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(cart => cart.TenantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TenantMembership>().WithMany().HasForeignKey(cart => new { cart.TenantId, cart.UserId })
            .HasPrincipalKey(member => new { member.TenantId, member.UserId }).OnDelete(DeleteBehavior.Cascade);
    }
}
