using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class StaffConfiguration : IEntityTypeConfiguration<StaffInvitation>, IEntityTypeConfiguration<StaffEmployment>
{
    public void Configure(EntityTypeBuilder<StaffInvitation> builder)
    {
        builder.ToTable("StaffInvitations");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(row => row.TenantId);
        builder.Property(row => row.Revision).IsConcurrencyToken();
        builder.HasIndex(row => row.LinkId).IsUnique();
        builder.HasIndex(row => new { row.TenantId, row.NormalizedEmail }).IsUnique().HasFilter("\"Status\" = 'Pending'");
        builder.HasIndex(row => new { row.NormalizedEmail, row.Status });
    }

    public void Configure(EntityTypeBuilder<StaffEmployment> builder)
    {
        builder.ToTable("StaffEmployments");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(row => row.TenantId);
        builder.HasOne<User>().WithMany().HasForeignKey(row => row.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(row => row.Revision).IsConcurrencyToken();
        builder.HasIndex(row => row.OfferExpiresAtUtc).HasFilter("\"OfferExpiresAtUtc\" IS NOT NULL");
        builder.HasIndex(row => row.UserId).IsUnique().HasFilter("\"EndedAtUtc\" IS NULL");
        builder.HasIndex(row => new { row.TenantId, row.StaffId }).IsUnique().HasFilter("\"EndedAtUtc\" IS NULL");
    }
}
