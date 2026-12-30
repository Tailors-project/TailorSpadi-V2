using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    public void Configure(EntityTypeBuilder<TenantMembership> builder)
    {
        builder.ToTable("TenantMemberships");
        builder.HasKey(membership => membership.Id);
        builder.Property(membership => membership.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasAlternateKey(membership => new { membership.TenantId, membership.UserId });
        builder.HasIndex(membership => membership.UserId);
        // Deactivated employees remain affiliated. Customer accounts may belong to many shops.
        builder.HasIndex(membership => membership.UserId, "OneBusinessPerWorker")
            .IsUnique()
            .HasFilter("\"Role\" IN ('TenantOwner', 'TenantManager', 'TenantStaff')");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(membership => membership.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(membership => membership.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
