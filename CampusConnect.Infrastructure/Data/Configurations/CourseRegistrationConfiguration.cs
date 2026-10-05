using CampusConnect.Domain.Entities.Enrollment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class CourseRegistrationConfiguration
    : IEntityTypeConfiguration<CourseRegistration>
{
    public void Configure(EntityTypeBuilder<CourseRegistration> builder)
    {
        builder.ToTable("CourseRegistrations");

        // Snapshotted at registration time so an audit trail survives a later credit change.
        builder.Property(x => x.CreditHours).HasPrecision(3, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // The database-level guarantee against duplicate registration. The service check
        // gives a friendly message; this index is what actually prevents the race.
        builder.HasIndex(x => new { x.OfferingId, x.StudentId }).IsUnique();

        // Drives "my current registrations" and the credit total on every list screen.
        builder.HasIndex(x => new { x.StudentId, x.Status });

        builder.HasIndex(x => new { x.OfferingId, x.Status });

        builder.HasIndex(x => x.RegisteredAt);

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade: a registration has no meaning without its offering.
        builder.HasOne(x => x.Offering)
            .WithMany(x => x.Registrations)
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}