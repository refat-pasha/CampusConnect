using CampusConnect.Domain.Entities.Teaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class AssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> builder)
    {
        builder.ToTable("Assignments");

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.MaxMarks).HasPrecision(6, 2);
        builder.Property(x => x.AttachmentOriginalFileName).HasMaxLength(260);

        builder.Property(x => x.AllowsLateSubmission).HasDefaultValue(true);
        builder.Property(x => x.IsGraded).HasDefaultValue(true);
        builder.Property(x => x.IsPublished).HasDefaultValue(true);

        // A teacher's list is ordered by deadline across every section they teach.
        builder.HasIndex(x => new { x.OfferingId, x.DueAt });

        builder.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Submissions)
            .WithOne(x => x.Assignment!)
            .HasForeignKey(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        builder.ToTable("AssignmentSubmissions");

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.MarksAwarded).HasPrecision(6, 2);
        builder.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100);
        builder.Property(x => x.Feedback).HasMaxLength(2000);

        // One submission per student per assignment. The service updates the existing row on
        // re-submission, so this index is what makes a duplicate physically impossible.
        builder.HasIndex(x => new { x.AssignmentId, x.StudentId }).IsUnique();

        // Drives "my assignments" for the student dashboard.
        builder.HasIndex(x => new { x.StudentId, x.Status });

        // Restrict: a student record must never disappear and silently orphan their work.
        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}