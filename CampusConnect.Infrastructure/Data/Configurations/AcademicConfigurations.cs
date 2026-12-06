using CampusConnect.Domain.Entities.Academics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.ToTable("Programs");

        builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // Credits are decimal so half-credit courses and totals stay exact.
        builder.Property(x => x.TotalCreditsRequired).HasPrecision(5, 2);
        builder.Property(x => x.Level).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(x => x.Code).IsUnique();

        // Restrict: deleting a department must not silently orphan its programs.
        builder.HasOne(x => x.Department)
            .WithMany(x => x.Programs)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BatchConfiguration : IEntityTypeConfiguration<Batch>
{
    public void Configure(EntityTypeBuilder<Batch> builder)
    {
        builder.ToTable("Batches");

        builder.Property(x => x.Name).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        builder.HasIndex(x => x.Code).IsUnique();

        builder.HasOne(x => x.Program)
            .WithMany(x => x.Batches)
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SemesterConfiguration : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("Semesters");

        builder.Property(x => x.Name).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.IsCurrent).HasDefaultValue(false);
        builder.Property(x => x.IsRegistrationOpen).HasDefaultValue(false);
        builder.Property(x => x.Term).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(x => x.Code).IsUnique();

        // Filtered unique index: at most one current semester, and only one row can hold it.
        builder.HasIndex(x => x.IsCurrent)
            .IsUnique()
            .HasFilter("[IsCurrent] = 1")
            .HasDatabaseName("IX_Semesters_OnlyOneCurrent");
    }
}

internal sealed class ClassroomConfiguration : IEntityTypeConfiguration<Classroom>
{
    public void Configure(EntityTypeBuilder<Classroom> builder)
    {
        builder.ToTable("Classrooms");

        builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
        builder.Property(x => x.Building).HasMaxLength(100);
        builder.Property(x => x.RoomNumber).IsRequired().HasMaxLength(20);
        builder.Property(x => x.RoomType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        builder.HasIndex(x => x.Code).IsUnique();

        // Room conflicts are detected on (classroom, weekday, start time).
        builder.HasIndex(x => x.Id).HasDatabaseName("IX_Classrooms_Lookup");
    }
}