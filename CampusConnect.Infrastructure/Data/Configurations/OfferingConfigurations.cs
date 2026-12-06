using CampusConnect.Domain.Entities.Academics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class CourseOfferingConfiguration : IEntityTypeConfiguration<CourseOffering>
{
    public void Configure(EntityTypeBuilder<CourseOffering> builder)
    {
        builder.ToTable("CourseOfferings");

        builder.Property(x => x.SectionCode).IsRequired().HasMaxLength(10);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.DeliveryMode).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // A course may not run twice with the same section in one semester.
        builder.HasIndex(x => new { x.SemesterId, x.CourseId, x.SectionCode }).IsUnique();

        // Supports the student registration screen and the teacher timetable.
        builder.HasIndex(x => new { x.SemesterId, x.CourseId });
        builder.HasIndex(x => new { x.TeacherId, x.SemesterId });

        builder.HasOne(x => x.Course)
            .WithMany(x => x.Offerings)
            .HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Semester)
            .WithMany(x => x.Offerings)
            .HasForeignKey(x => x.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Teacher)
            .WithMany(x => x.Offerings)
            .HasForeignKey(x => x.TeacherId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClassScheduleConfiguration : IEntityTypeConfiguration<ClassSchedule>
{
    public void Configure(EntityTypeBuilder<ClassSchedule> builder)
    {
        builder.ToTable("ClassSchedules");

        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.RoomType).HasConversion<string>().HasMaxLength(20);

        // Room conflict detection reads exactly this shape.
        builder.HasIndex(x => new { x.ClassroomId, x.DayOfWeek, x.StartTime });
        builder.HasIndex(x => new { x.OfferingId, x.DayOfWeek });

        builder.HasOne(x => x.Offering)
            .WithMany(x => x.Schedules)
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Classroom)
            .WithMany(x => x.Schedules)
            .HasForeignKey(x => x.ClassroomId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}