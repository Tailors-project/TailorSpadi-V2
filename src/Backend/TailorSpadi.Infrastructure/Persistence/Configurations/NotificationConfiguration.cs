using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasOne<TenantMembership>().WithMany()
            .HasForeignKey(n => new { n.TenantId, n.RecipientId })
            .HasPrincipalKey(m => new { m.TenantId, m.UserId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => n.CreatedAtUtc).HasFilter("\"BroadcastAtUtc\" IS NULL");
        builder.HasIndex(n => new { n.TenantId, n.RecipientId, n.EventKey }).IsUnique();
        builder.HasIndex(n => new { n.TenantId, n.RecipientId, n.CreatedAtUtc });
        builder.HasIndex(n => n.NextAttemptUtc).HasFilter("\"NextAttemptUtc\" IS NOT NULL");
    }
}
