using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasIndex(n => new { n.TenantId, n.RecipientId, n.EventKey }).IsUnique();
        builder.HasIndex(n => new { n.TenantId, n.RecipientId, n.CreatedAtUtc });
        builder.HasIndex(n => n.NextAttemptUtc).HasFilter("\"NextAttemptUtc\" IS NOT NULL");
    }
}
