using CampusConnect.Domain.Entities.Academics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class GradeScaleConfiguration : IEntityTypeConfiguration<GradeScale>
{
    public void Configure(EntityTypeBuilder<GradeScale> builder)
    {
        builder.ToTable("GradeScales");

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();

        // One active scale at a time. The filtered unique index makes a double activation
        // impossible at the database level rather than relying on application code alone.
        builder.HasIndex(x => x.IsActive)
            .IsUnique()
            .HasFilter("[IsActive] = 1");

        builder.HasMany(x => x.Bands)
            .WithOne(x => x.GradeScale)
            .HasForeignKey(x => x.GradeScaleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GradeBandConfiguration : IEntityTypeConfiguration<GradeBand>
{
    public void Configure(EntityTypeBuilder<GradeBand> builder)
    {
        builder.ToTable("GradeBands");

        builder.Property(x => x.Letter).HasMaxLength(10).IsRequired();
        builder.Property(x => x.MinPercentage).HasPrecision(5, 2);
        builder.Property(x => x.MaxPercentage).HasPrecision(5, 2);
        builder.Property(x => x.GradePoint).HasPrecision(4, 2);
        builder.Property(x => x.IsPass).HasDefaultValue(true);

        // One letter per scale.
        builder.HasIndex(x => new { x.GradeScaleId, x.Letter }).IsUnique();
        builder.HasIndex(x => new { x.GradeScaleId, x.MinPercentage });
    }
}

internal sealed class ExamConfiguration : IEntityTypeConfiguration<Exam>
{
    public void Configure(EntityTypeBuilder<Exam> builder)
    {
        builder.ToTable("Exams");

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ExamType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.RequiresAttendanceEligibility).HasDefaultValue(true);

        // The student's exam timetable is always read by start time.
        builder.HasIndex(x => new { x.OfferingId, x.StartsAt });
        builder.HasIndex(x => x.StartsAt);

        builder.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Classroom)
            .WithMany()
            .HasForeignKey(x => x.ClassroomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Invigilator)
            .WithMany()
            .HasForeignKey(x => x.InvigilatorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CourseResultConfiguration : IEntityTypeConfiguration<CourseResult>
{
    public void Configure(EntityTypeBuilder<CourseResult> builder)
    {
        builder.ToTable("CourseResults");

        builder.Property(x => x.AttendanceMarks).HasPrecision(6, 2);
        builder.Property(x => x.AssignmentMarks).HasPrecision(6, 2);
        builder.Property(x => x.MidtermMarks).HasPrecision(6, 2);
        builder.Property(x => x.FinalMarks).HasPrecision(6, 2);
        builder.Property(x => x.AttendanceOutOf).HasPrecision(6, 2);
        builder.Property(x => x.AssignmentOutOf).HasPrecision(6, 2);
        builder.Property(x => x.MidtermOutOf).HasPrecision(6, 2);
        builder.Property(x => x.FinalOutOf).HasPrecision(6, 2);
        builder.Property(x => x.TotalPercentage).HasPrecision(5, 2);
        builder.Property(x => x.GradePoint).HasPrecision(4, 2);
        builder.Property(x => x.LetterGrade).HasMaxLength(10);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.IsPublished).HasDefaultValue(false);

        // One result per student per offering. This is the database-level guarantee against a
        // duplicate that would double-count credits in the CGPA.
        builder.HasIndex(x => new { x.OfferingId, x.StudentId }).IsUnique();

        // Drives "my results" and the transcript, both filtered by published state.
        builder.HasIndex(x => new { x.StudentId, x.Status });

        builder.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: a result is a permanent academic record and must never be destroyed by
        // the removal of a student row.
        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.GradeScale)
            .WithMany()
            .HasForeignKey(x => x.GradeScaleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}