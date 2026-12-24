using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Infrastructure.Persistence.Configurations;

public sealed class MeasurementProfileConfiguration : IEntityTypeConfiguration<MeasurementProfile>
{
    public void Configure(EntityTypeBuilder<MeasurementProfile> builder)
    {
        builder.ToTable("MeasurementProfiles");
        builder.Property(row => row.ConfirmedAtUtc).IsConcurrencyToken();
        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Name).HasMaxLength(80);
        builder.Property(profile => profile.Unit).HasMaxLength(2);
        builder.Property(profile => profile.ValuesJson).HasColumnType("jsonb");
        builder.HasOne<User>().WithMany().HasForeignKey(profile => profile.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
