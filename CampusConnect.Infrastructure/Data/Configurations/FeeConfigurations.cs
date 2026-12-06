using CampusConnect.Domain.Entities.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class FeeStructureConfiguration : IEntityTypeConfiguration<FeeStructure>
{
    public void Configure(EntityTypeBuilder<FeeStructure> builder)
    {
        builder.ToTable("FeeStructures");

        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AcademicYear).HasMaxLength(20).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();

        // One active structure per program. The NULL branch is the university-wide levy, which
        // SQL Server treats as one value in a filtered index, so at most one can exist.
        builder.HasIndex(x => new { x.ProgramId, x.IsActive })
            .IsUnique()
            .HasFilter("[IsActive] = 1");

        builder.HasMany(x => x.Items)
            .WithOne(x => x.FeeStructure)
            .HasForeignKey(x => x.FeeStructureId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Program)
            .WithMany()
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FeeItemConfiguration : IEntityTypeConfiguration<FeeItem>
{
    public void Configure(EntityTypeBuilder<FeeItem> builder)
    {
        builder.ToTable("FeeItems");

        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(14, 2);
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(30);

        // Code is unique within a structure, not globally: two intakes may both have "TUI".
        builder.HasIndex(x => new { x.FeeStructureId, x.Code }).IsUnique();
    }
}

internal sealed class StudentFeeConfiguration : IEntityTypeConfiguration<StudentFee>
{
    public void Configure(EntityTypeBuilder<StudentFee> builder)
    {
        builder.ToTable("StudentFees");

        builder.Property(x => x.TotalAmount).HasPrecision(14, 2);
        builder.Property(x => x.DiscountAmount).HasPrecision(14, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(14, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // One sheet per student per structure: re-issuing must update, never duplicate.
        builder.HasIndex(x => new { x.StudentId, x.FeeStructureId }).IsUnique();

        // Drives the outstanding report, which filters on status and sorts by due date.
        builder.HasIndex(x => new { x.Status, x.DueDate });

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.FeeStructure)
            .WithMany()
            .HasForeignKey(x => x.FeeStructureId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");

        builder.Property(x => x.Amount).HasPrecision(14, 2);
        builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Reference).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(500);

        // A bank reference must not be recorded twice: duplicate money is worse than no money.
        builder.HasIndex(x => x.Reference)
            .IsUnique()
            .HasFilter("[Reference] IS NOT NULL");

        // The receipt is the student-facing proof of payment, so it must be unique.
        builder.HasIndex(x => x.ReceiptNumber).IsUnique();

        builder.HasIndex(x => new { x.StudentFeeId, x.Status });

        // WithMany names the existing Payments collection. A bare WithMany() leaves EF to invent a
        // shadow navigation, and because StudentFee also declares a Payments property it
        // creates a duplicate foreign key (StudentFeeId1) beside the real one — a dead column
        // with its own index that no insert ever writes to.
        builder.HasOne(x => x.StudentFee)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.StudentFeeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ScholarshipConfiguration : IEntityTypeConfiguration<Scholarship>
{
    public void Configure(EntityTypeBuilder<Scholarship> builder)
    {
        builder.ToTable("Scholarships");

        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Amount).HasPrecision(14, 2);
        builder.Property(x => x.Percentage).HasPrecision(5, 2);
        builder.Property(x => x.MaxAward).HasPrecision(14, 2);

        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class StudentScholarshipConfiguration : IEntityTypeConfiguration<StudentScholarship>
{
    public void Configure(EntityTypeBuilder<StudentScholarship> builder)
    {
        builder.ToTable("StudentScholarships");

        builder.Property(x => x.AwardedAmount).HasPrecision(14, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);

        // The same bursary cannot be awarded twice against one sheet; awarding a *different* one
        // is allowed, which is why the index is composite rather than per student.
        builder.HasIndex(x => new { x.StudentFeeId, x.ScholarshipId }).IsUnique();

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Scholarship)
            .WithMany()
            .HasForeignKey(x => x.ScholarshipId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.StudentFee)
            .WithMany()
            .HasForeignKey(x => x.StudentFeeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}