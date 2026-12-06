using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("Students");

        builder.Property(x => x.StudentNumber).IsRequired().HasMaxLength(20);
        builder.Property(x => x.FirstName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.LastName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Phone).HasMaxLength(20);
        builder.Property(x => x.Nationality).HasMaxLength(60);
        builder.Property(x => x.BloodGroup).HasMaxLength(10);
        builder.Property(x => x.PermanentAddress).HasMaxLength(400);
        builder.Property(x => x.GuardianName).HasMaxLength(150);
        builder.Property(x => x.GuardianPhone).HasMaxLength(20);
        builder.Property(x => x.ProfileImagePath).HasMaxLength(300);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        builder.Property(x => x.Gender).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        builder.Property(x => x.CurrentCgpa).HasPrecision(4, 2);
        builder.Property(x => x.CreditsEarned).HasPrecision(6, 2).HasDefaultValue(0m);

        builder.HasIndex(x => x.StudentNumber).IsUnique();

        // Supports the admin filter "department + program + batch".
        builder.HasIndex(x => new { x.DepartmentId, x.ProgramId, x.BatchId });

        // Filtered index so probation lookups stay cheap as the table grows.
        builder.HasIndex(x => x.Status)
            .HasFilter("[IsDeleted] = 0");

        // Name search on the student list page.
        builder.HasIndex(x => new { x.LastName, x.FirstName });

        builder.HasOne(x => x.Department)
            .WithMany(x => x.Students)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Program)
            .WithMany(x => x.Students)
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Batch)
            .WithMany(x => x.Students)
            .HasForeignKey(x => x.BatchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TeacherConfiguration : IEntityTypeConfiguration<Teacher>
{
    public void Configure(EntityTypeBuilder<Teacher> builder)
    {
        builder.ToTable("Teachers");

        builder.Property(x => x.EmployeeNumber).IsRequired().HasMaxLength(20);
        builder.Property(x => x.FirstName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.LastName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Phone).HasMaxLength(20);
        builder.Property(x => x.Designation).HasMaxLength(80);
        builder.Property(x => x.Qualification).HasMaxLength(150);
        builder.Property(x => x.Specialization).HasMaxLength(200);
        builder.Property(x => x.OfficeLocation).HasMaxLength(120);
        builder.Property(x => x.ProfileImagePath).HasMaxLength(300);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.MaxWeeklyLoadHours).HasPrecision(4, 1);

        builder.HasIndex(x => x.EmployeeNumber).IsUnique();
        builder.HasIndex(x => new { x.DepartmentId, x.IsActive });

        builder.HasOne(x => x.Department)
            .WithMany(x => x.Teachers)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Head of department: no cascade, so removing a teacher never nulls the
        // department head reference without an explicit decision.
        builder.HasOne(x => x.HeadedDepartment)
            .WithOne()
            .HasForeignKey<Department>(x => x.HeadOfDepartmentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}