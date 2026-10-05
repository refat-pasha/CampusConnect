using CampusConnect.Domain.Entities.Teaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class AttendanceSessionConfiguration : IEntityTypeConfiguration<AttendanceSession>
{
    public void Configure(EntityTypeBuilder<AttendanceSession> builder)
    {
        builder.ToTable("AttendanceSessions");

        // Prevents two sheets for the same offering on the same date, which would otherwise
        // let a teacher silently create a duplicate session with conflicting records.
        // The unique index also serves as the lookup index for an offering's history.
        builder.HasIndex(x => new { x.OfferingId, x.SessionDate }).IsUnique();

        // One offering's history is always read newest-first.
        builder.HasIndex(x => x.SessionDate);

        builder.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: a schedule may be removed after classes have been taught against it, and
        // the attendance history must survive that removal.
        builder.HasOne(x => x.ClassSchedule)
            .WithMany()
            .HasForeignKey(x => x.ClassScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Records)
            .WithOne(x => x.Session!)
            .HasForeignKey(x => x.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StudentAttendanceConfiguration : IEntityTypeConfiguration<StudentAttendance>
{
    public void Configure(EntityTypeBuilder<StudentAttendance> builder)
    {
        builder.ToTable("StudentAttendances");

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // One record per student per session. This is the database-level guarantee; the
        // service re-checks so the teacher gets a friendly message instead of a constraint error.
        builder.HasIndex(x => new { x.SessionId, x.StudentId }).IsUnique();

        // Drives the per-course percentage for a student on the dashboard.
        builder.HasIndex(x => new { x.StudentId, x.Status });

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Session)
            .WithMany(x => x.Records)
            .HasForeignKey(x => x.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}