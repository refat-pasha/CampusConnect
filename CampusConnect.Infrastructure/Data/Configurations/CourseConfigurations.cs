using CampusConnect.Domain.Entities.Academics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");

        builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.IsLab).HasDefaultValue(false);
        builder.Property(x => x.CourseType).HasConversion<string>().HasMaxLength(20);

        // Credits are decimal(3,2): supports 0.5, 1.5 and 3.0 without rounding.
        builder.Property(x => x.CreditHours).HasPrecision(3, 2);

        builder.HasIndex(x => x.Code).IsUnique();

        // Supports the catalog filter "department + level + active".
        builder.HasIndex(x => new { x.DepartmentId, x.Level, x.IsActive });

        builder.HasOne(x => x.Department)
            .WithMany(x => x.Courses)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CoursePrerequisiteConfiguration : IEntityTypeConfiguration<CoursePrerequisite>
{
    public void Configure(EntityTypeBuilder<CoursePrerequisite> builder)
    {
        builder.ToTable("CoursePrerequisites");

        builder.Property(x => x.MinimumGradePoint).HasPrecision(3, 2);
        builder.Property(x => x.MinimumGradeRequired).HasDefaultValue(true);

        // A course may not list the same prerequisite twice.
        builder.HasIndex(x => new { x.CourseId, x.PrerequisiteCourseId }).IsUnique();

        // Cascade is safe here: this is a rule child row with meaning of its own only
        // while both courses exist.
        builder.HasOne(x => x.Course)
            .WithMany(x => x.Prerequisites)
            .HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PrerequisiteCourse)
            .WithMany(x => x.PrerequisiteOf)
            .HasForeignKey(x => x.PrerequisiteCourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProgramCourseConfiguration : IEntityTypeConfiguration<ProgramCourse>
{
    public void Configure(EntityTypeBuilder<ProgramCourse> builder)
    {
        builder.ToTable("ProgramCourses");

        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);

        // A course appears at most once in a program's curriculum.
        builder.HasIndex(x => new { x.ProgramId, x.CourseId }).IsUnique();

        // Powers "what is required in semester 3" and the progress tracker.
        builder.HasIndex(x => new { x.ProgramId, x.SemesterNumber });

        builder.HasOne(x => x.Program)
            .WithMany(x => x.Curriculum)
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Course)
            .WithMany(x => x.Programs)
            .HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}