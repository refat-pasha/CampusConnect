namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Finance;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds a fee structure, fee sheets for the seeded students, some payments and two
/// scholarships so billing, collection, outstanding and bursary flows are demonstrable.
/// </summary>
/// <remarks>
/// Idempotent: skipped once any fee sheet exists, so real money records are never overwritten.
/// Every sheet total is the sum of its structure's items and every status is derived by the real
/// <c>FeeBalanceCalculator</c>, so the demo data cannot contradict the rules that reject it.
/// </remarks>
public sealed class FinanceSeeder(AppDbContext db, ILogger<FinanceSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var structure = await EnsureStructureAsync(cancellationToken);
        var scholarships = await EnsureScholarshipsAsync(cancellationToken);

        if (await db.StudentFees.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var students = await db.Students
            .AsNoTracking()
            .OrderBy(s => s.StudentNumber)
            .ToListAsync(cancellationToken);

        if (students.Count == 0)
        {
            logger.LogWarning("Finance seeding skipped: no students exist yet.");
            return;
        }

        var items = await db.FeeItems
            .AsNoTracking()
            .Where(i => i.FeeStructureId == structure.Id)
            .ToListAsync(cancellationToken);

        var total = items.Sum(i => i.Amount);

        // The second sheet is both part-paid and past its due date, so the overdue-and-still-
        // owing path has real data behind it. The first is settled, the rest are current.
        var today = DateOnly.FromDateTime(DateTime.Now);
        var sheets = new List<StudentFee>();

        for (var i = 0; i < students.Count; i++)
        {
            var sheet = new StudentFee
            {
                StudentId = students[i].Id,
                FeeStructureId = structure.Id,
                TotalAmount = total,
                DiscountAmount = 0m,
                PaidAmount = 0m,
                DueDate = i == 1 ? today.AddDays(-21) : today.AddDays(45),
                Status = FeeStatus.Unpaid
            };

            if (i == 0)
            {
                sheet.PaidAmount = total;
                sheet.Status = FeeStatus.Paid;
            }
            else if (i <= 2)
            {
                sheet.PaidAmount = Math.Round(total * (i == 1 ? 0.4m : 0.25m), 2);
                sheet.Status = FeeBalanceCalculator.StatusFor(total, 0m, sheet.PaidAmount);
            }

            sheets.Add(sheet);
        }

        db.StudentFees.AddRange(sheets);
        await db.SaveChangesAsync(cancellationToken);

        await SeedPaymentsAsync(sheets, today, cancellationToken);
        await SeedAwardAsync(students, sheets, items, total, scholarships, today, cancellationToken);

        logger.LogInformation(
            "Seeded fee structure '{Code}' with {Items} item(s), {Sheets} fee sheet(s) and " +
            "{Payments} payment(s).",
            structure.Code, items.Count, sheets.Count, await db.Payments.CountAsync(cancellationToken));
    }

    /// <summary>Payments mirroring the sheets' paid totals, on the repository's receipt sequence.</summary>
    private async Task SeedPaymentsAsync(
        IReadOnlyList<StudentFee> sheets,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var payments = new List<Payment>();
        var receipt = 1;

        for (var i = 0; i < sheets.Count; i++)
        {
            if (sheets[i].PaidAmount <= 0m)
            {
                continue;
            }

            payments.Add(new Payment
            {
                StudentFeeId = sheets[i].Id,
                Amount = sheets[i].PaidAmount,
                Method = i % 2 == 0 ? PaymentMethod.BankTransfer : PaymentMethod.Cash,
                PaidOn = today.AddDays(-10),
                Status = PaymentStatus.Recorded,
                Reference = $"SEED-{receipt:D6}",
                ReceiptNumber = $"RCP-{today.Year}-{receipt++:D6}"
            });
        }

        db.Payments.AddRange(payments);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Awards the merit bursary to the second student, whose sheet is both discounted and
    /// overdue — the combination worth having demo data for.
    /// </summary>
    private async Task SeedAwardAsync(
        IReadOnlyList<Student> students,
        IReadOnlyList<StudentFee> sheets,
        IReadOnlyList<FeeItem> items,
        decimal total,
        IReadOnlyList<Scholarship> scholarships,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (students.Count < 2 || scholarships.Count == 0)
        {
            return;
        }

        var merit = scholarships[0];
        var tuition = items.Where(i => i.IsTuitionWaivable && !i.IsOptional).Sum(i => i.Amount);

        var award = FeeBalanceCalculator.AwardFor(
            merit.Type, merit.Amount, merit.Percentage, merit.MaxAward, tuition, total);

        if (award <= 0m)
        {
            return;
        }

        var sheet = sheets[1];
        sheet.DiscountAmount = award;
        sheet.Status = FeeBalanceCalculator.StatusFor(total, award, sheet.PaidAmount);

        db.StudentScholarships.Add(new StudentScholarship
        {
            StudentId = students[1].Id,
            ScholarshipId = merit.Id,
            StudentFeeId = sheet.Id,
            AwardedAmount = award,
            AwardedOn = today.AddDays(-15)
        });

        await db.SaveChangesAsync(cancellationToken);
    }
    /// <summary>Creates the active fee structure with a realistic itemised breakdown.</summary>
    private async Task<FeeStructure> EnsureStructureAsync(CancellationToken cancellationToken)
    {
        var existing = await db.FeeStructures
            .FirstOrDefaultAsync(s => s.IsActive, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var structure = new FeeStructure
        {
            Code = "UG-STD-2026",
            Name = "Undergraduate Standard Fees 2026",
            AcademicYear = "2026",
            IsActive = true
        };

        structure.Items.Add(Item("TUI", "Tuition fee", 40_000m, FeeCategory.Tuition, waivable: true));
        structure.Items.Add(Item("REG", "Registration fee", 3_000m, FeeCategory.Registration));
        structure.Items.Add(Item("LAB", "Laboratory fee", 5_000m, FeeCategory.Laboratory));
        structure.Items.Add(Item("LIB", "Library and resources", 2_000m, FeeCategory.Library));
        structure.Items.Add(Item("EXM", "Examination fee", 1_500m, FeeCategory.Examination));
        structure.Items.Add(Item("BUS", "Campus bus pass", 1_200m, FeeCategory.Transport, optional: true));

        db.FeeStructures.Add(structure);
        await db.SaveChangesAsync(cancellationToken);

        return structure;
    }

    private static FeeItem Item(
        string code,
        string name,
        decimal amount,
        FeeCategory category,
        bool waivable = false,
        bool optional = false) => new()
        {
            Code = code,
            Name = name,
            Amount = amount,
            Category = category,
            IsTuitionWaivable = waivable,
            IsOptional = optional
        };

    /// <summary>Creates the demo scholarships if they are missing.</summary>
    private async Task<IReadOnlyList<Scholarship>> EnsureScholarshipsAsync(
        CancellationToken cancellationToken)
    {
        var existing = await db.Scholarships
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            return existing;
        }

        db.Scholarships.AddRange(
            new Scholarship
            {
                Code = "MERIT-25",
                Name = "Merit Bursary (25% of tuition)",
                Type = ScholarshipType.TuitionPercentage,
                Percentage = 25m,
                MaxAward = 15_000m,
                Description = "Awarded to students in the top quartile of their programme."
            },
            new Scholarship
            {
                Code = "NEED-5000",
                Name = "Means-Tested Grant",
                Type = ScholarshipType.Amount,
                Amount = 5_000m,
                Description = "Fixed grant for students meeting the income threshold."
            });

        await db.SaveChangesAsync(cancellationToken);

        return await db.Scholarships
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);
    }
}