using CampusConnect.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<Domain.Entities.System.SystemSetting>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.System.SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Key)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Value).HasMaxLength(2000);
        builder.Property(x => x.ValueType).IsRequired().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Category).IsRequired().HasMaxLength(50);

        builder.HasIndex(x => x.Key).IsUnique();
        builder.HasIndex(x => x.Category);
    }
}