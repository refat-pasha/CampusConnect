using CampusConnect.Domain.Entities.Teaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class StudyMaterialConfiguration : IEntityTypeConfiguration<StudyMaterial>
{
    public void Configure(EntityTypeBuilder<StudyMaterial> builder)
    {
        builder.ToTable("StudyMaterials");

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // The stored name is an implementation detail of the storage layer and must never be
        // projected into a DTO or echoed back in a URL. It is indexed only for the rare
        // administrative lookup of a specific file.
        builder.Property(x => x.StoredFileName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.StorageFolder).HasMaxLength(50).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(120).IsRequired();

        builder.HasIndex(x => x.StoredFileName);

        // The browse screen filters on offering + status and orders by upload time.
        builder.HasIndex(x => new { x.OfferingId, x.Status, x.CreatedAt });
        builder.HasIndex(x => x.Type);

        builder.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}