namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Finance;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>Fee queries resolved as SQL projections.</summary>
public sealed class FeeRepository(AppDbContext db) : IFeeRepository
{
    public async Task<IReadOnlyList<StudentFeeDto>> GetStudentFeesAsync(
        Guid studentId,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var sheets = await db.StudentFees
            .AsNoTracking()
            .Where(f => f.StudentId == studentId)
            .OrderByDescending(f => f.DueDate)
            .Select(f => new
            {
                f.Id,
                f.StudentId,
                f.Student.StudentNumber,
                StudentName = f.Student.FirstName + " " + f.Student.LastName,
                f.FeeStructureId,
                StructureName = f.FeeStructure.Name,
                f.FeeStructure.AcademicYear,
                f.TotalAmount,
                f.DiscountAmount,
                f.PaidAmount,
                f.DueDate,
                f.Status,
                f.Notes
            })
            .ToListAsync(cancellationToken);

        if (sheets.Count == 0)
        {
            return [];
        }

        var ids = sheets.Select(s => s.Id).ToList();

        // The child collections are fetched in two set-based queries rather than per sheet.
        // A per-sheet round trip is an N+1 that shows up as a slow page the moment a student
        // has several years of fees.
        // The sheet's line items live on its shared fee structure, so the structures are resolved
        // first and the items fetched for those ids in one query — no per-sheet round trip.
        var structureIds = sheets.Select(s => s.FeeStructureId).Distinct().ToList();

        var lines = await db.FeeItems
            .AsNoTracking()
            .Where(i => structureIds.Contains(i.FeeStructureId))
            .OrderBy(i => i.Code)
            .Select(i => new
            {
                FeeLine = new FeeLineDto
                {
                    FeeItemId = i.Id,
                    Code = i.Code,
                    Name = i.Name,
                    Amount = i.Amount,
                    Category = i.Category,
                    IsOptional = i.IsOptional,
                    IsTuitionWaivable = i.IsTuitionWaivable
                },
                i.FeeStructureId
            })
            .ToListAsync(cancellationToken);

        var linesByStructure = lines
            .GroupBy(l => l.FeeStructureId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<FeeLineDto>)[.. g.Select(l => l.FeeLine)]);

        var payments = await db.Payments
            .AsNoTracking()
            .Where(p => ids.Contains(p.StudentFeeId))
            .OrderByDescending(p => p.PaidOn)
            .Select(p => new
            {
                p.StudentFeeId,
                Dto = new PaymentDto
                {
                    PaymentId = p.Id,
                    Amount = p.Amount,
                    Method = p.Method,
                    PaidOn = p.PaidOn,
                    Status = p.Status,
                    Reference = p.Reference,
                    Notes = p.Notes,
                    ReceiptNumber = p.ReceiptNumber
                }
            })
            .ToListAsync(cancellationToken);

        var awards = await db.StudentScholarships
            .AsNoTracking()
            .Where(a => ids.Contains(a.StudentFeeId))
            .Select(a => new
            {
                a.StudentFeeId,
                Dto = new StudentScholarshipDto
                {
                    AwardId = a.Id,
                    ScholarshipId = a.ScholarshipId,
                    ScholarshipName = a.Scholarship.Name,
                    AwardedAmount = a.AwardedAmount,
                    AwardedOn = a.AwardedOn,
                    IsRevoked = a.IsRevoked
                }
            })
            .ToListAsync(cancellationToken);

        // Balance and status are recomputed in memory from the raw figures rather than trusted
        // from the stored column. A sheet whose cached status disagrees with its money would
        // tell a student they owe nothing while still asking them for it.
        return
        [
            .. sheets.Select(s =>
            {
                var balance = FeeBalanceCalculator.Balance(
                    s.TotalAmount, s.DiscountAmount, s.PaidAmount);

                var overdue = balance > 0m && s.DueDate < today;

                return new StudentFeeDto
                {
                    StudentFeeId = s.Id,
                    StudentId = s.StudentId,
                    StudentNumber = s.StudentNumber,
                    StudentName = s.StudentName,
                    StructureName = s.StructureName,
                    AcademicYear = s.AcademicYear,
                    TotalAmount = s.TotalAmount,
                    DiscountAmount = s.DiscountAmount,
                    PaidAmount = s.PaidAmount,
                    BalanceAmount = balance,
                    DueDate = s.DueDate,
                    // A cancelled sheet keeps its status. Recomputing it from the money can
                    // only produce Unpaid/PartiallyPaid/Paid/Waived, so a cancelled sheet would
                    // have been reported as owed and counted in the student's total, while the
                    // ledger and summary excluded it. Nothing writes Cancelled yet; this keeps
                    // the two views consistent for when something does.
                    Status = s.Status == FeeStatus.Cancelled
                        ? FeeStatus.Cancelled
                        : FeeBalanceCalculator.StatusFor(
                            s.TotalAmount, s.DiscountAmount, s.PaidAmount),
                    IsOverdue = overdue && s.Status != FeeStatus.Cancelled,
                    DaysOverdue = overdue ? today.DayNumber - s.DueDate.DayNumber : 0,
                    Lines = linesByStructure.GetValueOrDefault(s.FeeStructureId) ?? [],
                    Payments = [.. payments
                        .Where(p => p.StudentFeeId == s.Id && p.Dto.Status == PaymentStatus.Recorded)
                        .Select(p => p.Dto)],
                    Scholarships = [.. awards
                        .Where(a => a.StudentFeeId == s.Id)
                        .Select(a => a.Dto)]
                };
            })
        ];
    }
    public async Task<IReadOnlyList<FeeLedgerRowDto>> GetLedgerAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        return await db.StudentFees
            .AsNoTracking()
            .Where(f => f.Status != FeeStatus.Cancelled)
            .OrderBy(f => f.DueDate)
            .ThenBy(f => f.Student.StudentNumber)
            .Select(f => new FeeLedgerRowDto
            {
                StudentFeeId = f.Id,
                StudentId = f.StudentId,
                StudentNumber = f.Student.StudentNumber,
                StudentName = f.Student.FirstName + " " + f.Student.LastName,
                StructureName = f.FeeStructure.Name,
                TotalAmount = f.TotalAmount,
                DiscountAmount = f.DiscountAmount,
                PaidAmount = f.PaidAmount,
                // Balance is computed rather than stored, so the ledger can never show an
                // amount that disagrees with the three figures it is derived from.
                //
                // Floored per sheet, like every other money surface (FeeBalanceCalculator,
                // the student fee page, the dashboard). Unfloored, an over-covered sheet —
                // a bursary larger than the unpaid remainder — printed a negative balance here
                // while the student's own page showed 0.00 for the same sheet.
                BalanceAmount = f.TotalAmount - f.DiscountAmount - f.PaidAmount < 0
                    ? 0
                    : f.TotalAmount - f.DiscountAmount - f.PaidAmount,
                DueDate = f.DueDate,
                Status = f.Status,
                IsOverdue = f.TotalAmount - f.DiscountAmount - f.PaidAmount > 0 && f.DueDate < today
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<FeeSummaryDto> GetSummaryAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var active = db.StudentFees.Where(f => f.Status != FeeStatus.Cancelled);

        return new FeeSummaryDto
        {
            SheetCount = await active.CountAsync(cancellationToken),
            StudentCount = await active.Select(f => f.StudentId).Distinct().CountAsync(cancellationToken),
            TotalBilled = await active.SumAsync(f => f.TotalAmount, cancellationToken),
            TotalDiscounted = await active.SumAsync(f => f.DiscountAmount, cancellationToken),
            TotalCollected = await active.SumAsync(f => f.PaidAmount, cancellationToken),
            // Floored per sheet, matching the ledger rows above. Summing the raw expression
            // let every over-covered sheet reduce the institution's total outstanding, so the
            // headline figure was lower than the sum of the rows it claims to summarise.
            TotalOutstanding = await active.SumAsync(
                f => f.TotalAmount - f.DiscountAmount - f.PaidAmount < 0
                    ? 0
                    : f.TotalAmount - f.DiscountAmount - f.PaidAmount,
                cancellationToken),
            OverdueCount = await active
                .CountAsync(f => f.TotalAmount - f.DiscountAmount - f.PaidAmount > 0 && f.DueDate < today,
                    cancellationToken)
        };
    }

    public async Task<IReadOnlyList<ScholarshipOptionDto>> GetScholarshipOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.Scholarships
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ScholarshipOptionDto(
                s.Id, s.Name, s.Code, s.Type, s.Amount, s.Percentage, s.MaxAward))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StudentFeeOptionDto>> GetAwardableStudentsAsync(
        CancellationToken cancellationToken = default)
    {
        // Only sheets with something left to discount. Awarding a bursary to a settled sheet
        // would create a credit the finance office then has to chase back.
        return await db.StudentFees
            .AsNoTracking()
            .Where(f => f.Status != FeeStatus.Cancelled &&
                        f.TotalAmount - f.DiscountAmount - f.PaidAmount > 0)
            .OrderBy(f => f.Student.StudentNumber)
            .Select(f => new StudentFeeOptionDto(
                f.Id,
                f.StudentId,
                f.Student.StudentNumber,
                f.Student.FirstName + " " + f.Student.LastName,
                f.TotalAmount - f.DiscountAmount - f.PaidAmount))
            .ToListAsync(cancellationToken);
    }

    public async Task<FeeSheetSnapshot?> GetSheetAsync(
        Guid studentFeeId,
        CancellationToken cancellationToken = default)
    {
        return await db.StudentFees
            .AsNoTracking()
            .Where(f => f.Id == studentFeeId)
            .Select(f => new FeeSheetSnapshot(
                f.Id, f.StudentId, f.TotalAmount, f.DiscountAmount, f.PaidAmount, f.DueDate, f.Status))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<decimal> GetTuitionPortionAsync(
        Guid studentFeeId,
        CancellationToken cancellationToken = default)
    {
        // Only the tuition-bearing, mandatory lines count as the base for a percentage bursary.
        var structureId = await db.StudentFees
            .Where(f => f.Id == studentFeeId)
            .Select(f => f.FeeStructureId)
            .FirstOrDefaultAsync(cancellationToken);

        if (structureId == Guid.Empty)
        {
            return 0m;
        }

        return await db.FeeItems
            .Where(i => i.FeeStructureId == structureId)
            .Where(i => i.IsTuitionWaivable && !i.IsOptional)
            .SumAsync(i => (decimal?)i.Amount, cancellationToken) ?? 0m;
    }

    public async Task<string?> RecordPaymentAsync(
        PaymentWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var sheet = await db.StudentFees
            .FirstOrDefaultAsync(f => f.Id == model.StudentFeeId, cancellationToken)
            ?? throw new InvalidOperationException("Fee sheet not found.");

        // A bank reference must identify one payment. Checked up front for a friendly message;
        // the unique index still backs this up against a concurrent double submit.
        if (!string.IsNullOrWhiteSpace(model.Reference) &&
            await db.Payments.AnyAsync(
                p => p.Reference == model.Reference, cancellationToken))
        {
            return null;
        }

        var payment = new Payment
        {
            StudentFeeId = sheet.Id,
            Amount = model.Amount,
            Method = model.Method,
            PaidOn = model.PaidOn,
            Status = PaymentStatus.Recorded,
            Reference = model.Reference,
            Notes = model.Notes,
            ReceivedById = model.ReceivedById,
            ReceiptNumber = await NextReceiptNumberAsync(cancellationToken)
        };

        db.Payments.Add(payment);

        // The sheet's paid total is the sum of its recorded payments, so it is recomputed rather
        // than incremented. Re-adding a figure that a reversal already removed would leave the
        // sheet permanently out by that amount.
        await RecalculateSheetAsync(sheet, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return payment.ReceiptNumber;
    }

    /// <summary>
    /// Builds the next receipt number. Sequential rather than random so a gap in the sequence
    /// reveals a deleted record — which finance needs to be able to detect.
    /// </summary>
    private async Task<string> NextReceiptNumberAsync(CancellationToken cancellationToken)
    {
        var count = await db.Payments.CountAsync(cancellationToken);
        var year = DateTime.Now.Year;

        // The unique index on ReceiptNumber is the real guarantee; the retry handles the race
        // where two finance officers are paid at the same moment.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"RCP-{year}-{count + attempt + 1:D6}";
            var taken = await db.Payments.AnyAsync(p => p.ReceiptNumber == candidate, cancellationToken);

            if (!taken)
            {
                return candidate;
            }
        }

        // Falling back to the row id keeps the save working; uniqueness is still enforced by
        // the index, and a receipt containing a guid is unambiguous.
        return $"RCP-{DateTime.Now:yyyy}-{Guid.NewGuid():N}";
    }

    /// <summary>
    /// Re-derives a sheet's paid total and status from its recorded payments.
    /// </summary>
    /// <remarks>
    /// A database sum alone is wrong in both directions. EF Core queries go to the database and
    /// ignore the change tracker, so (a) a payment added moments earlier in the same method is
    /// invisible, and (b) a payment just marked Reversed in memory still looks Recorded on disk.
    /// Either way the sheet would disagree with its own payment rows. Locally-tracked
    /// additions and status changes are therefore folded in explicitly.
    /// </remarks>
    private async Task RecalculateSheetAsync(StudentFee sheet, CancellationToken cancellationToken)
    {
        // Payments whose recorded state differs locally, so the database rows must not count.
        var locallyChanged = db.ChangeTracker.Entries<Payment>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity.Id)
            .ToHashSet();

        var persisted = await db.Payments
            .Where(p => p.StudentFeeId == sheet.Id &&
                        p.Status == PaymentStatus.Recorded &&
                        !locallyChanged.Contains(p.Id))
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

        var tracked = db.ChangeTracker.Entries<Payment>()
            .Where(e => e.State == EntityState.Added &&
                        e.Entity.StudentFeeId == sheet.Id &&
                        e.Entity.Status == PaymentStatus.Recorded)
            .Sum(e => e.Entity.Amount);

        sheet.PaidAmount = persisted + tracked;
        sheet.Status = FeeBalanceCalculator.StatusFor(
            sheet.TotalAmount, sheet.DiscountAmount, sheet.PaidAmount);
    }

    public async Task<bool> ReversePaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await db.Payments
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

        // Already reversed: report failure rather than double-crediting the student.
        if (payment is null || payment.Status == PaymentStatus.Reversed)
        {
            return false;
        }

        payment.Status = PaymentStatus.Reversed;

        var sheet = await db.StudentFees
            .FirstOrDefaultAsync(f => f.Id == payment.StudentFeeId, cancellationToken);

        if (sheet is not null)
        {
            await RecalculateSheetAsync(sheet, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> HasScholarshipAwardAsync(
        Guid studentFeeId,
        Guid scholarshipId,
        CancellationToken cancellationToken = default)
        => await db.StudentScholarships.AnyAsync(
            a => a.StudentFeeId == studentFeeId && a.ScholarshipId == scholarshipId,
            cancellationToken);

    public async Task<bool> ApplyScholarshipAsync(
        ScholarshipAwardWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var sheet = await db.StudentFees
            .FirstOrDefaultAsync(f => f.Id == model.StudentFeeId, cancellationToken);

        if (sheet is null)
        {
            return false;
        }

        db.StudentScholarships.Add(new StudentScholarship
        {
            StudentFeeId = sheet.Id,
            StudentId = model.StudentId,
            ScholarshipId = model.ScholarshipId,
            AwardedAmount = model.AwardedAmount,
            AwardedOn = model.AwardedOn,
            Notes = model.Notes
        });

        sheet.DiscountAmount += model.AwardedAmount;
        sheet.Status = FeeBalanceCalculator.StatusFor(
            sheet.TotalAmount, sheet.DiscountAmount, sheet.PaidAmount);

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}