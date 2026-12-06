namespace CampusConnect.Application.Services.Fees;

using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using Microsoft.Extensions.Logging;

public interface IFeeService
{
    /// <summary>Everything the student's fee screen renders.</summary>
    Task<StudentFeePageDto?> GetStudentFeePageAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>The finance ledger, for collection and outstanding review.</summary>
    Task<(IReadOnlyList<FeeLedgerRowDto> Rows, FeeSummaryDto Summary)> GetLedgerAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a payment. The overpayment and positivity rules are delegated to
    /// <see cref="FeeBalanceCalculator"/>; this service gathers and persists.
    /// </summary>
    Task<Result<string>> RecordPaymentAsync(
        Guid receivedById,
        PaymentFormDto form,
        CancellationToken cancellationToken = default);

    /// <summary>Reverses a payment rather than deleting it, keeping the audit trail.</summary>
    Task<Result> ReversePaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// <summary>Awards a scholarship, discounting the student's outstanding sheet.</summary>
    Task<Result<decimal>> AwardScholarshipAsync(
        ScholarshipAwardFormDto form,
        CancellationToken cancellationToken = default);

    /// <summary>Pickers for the award form.</summary>
    Task<(IReadOnlyList<StudentFeeOptionDto> Students, IReadOnlyList<ScholarshipOptionDto> Scholarships)>
        GetAwardOptionsAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Fee orchestration: reads the sheet, delegates every judgement to
/// <see cref="FeeBalanceCalculator"/>, then persists. No money arithmetic happens here.
/// </summary>
public sealed class FeeService(
    IFeeRepository repository,
    IDateTimeProvider clock,
    ILogger<FeeService> logger) : IFeeService
{
    // Due dates are calendar dates, so the local date is correct: a bill due "on the 5th"
    // cannot depend on which timezone the server happens to run in.
    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow);

    public async Task<StudentFeePageDto?> GetStudentFeePageAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var sheets = await repository.GetStudentFeesAsync(studentId, Today, cancellationToken);

        if (sheets.Count == 0)
        {
            return null;
        }

        return new StudentFeePageDto
        {
            StudentId = studentId,
            StudentNumber = sheets[0].StudentNumber,
            StudentName = sheets[0].StudentName,
            Sheets = sheets,
            TotalBilled = sheets.Sum(s => s.TotalAmount),
            TotalOwed = sheets.Sum(s => s.BalanceAmount),
            TotalPaid = sheets.Sum(s => s.PaidAmount),
            TotalDiscounted = sheets.Sum(s => s.DiscountAmount)
        };
    }

    public async Task<(IReadOnlyList<FeeLedgerRowDto> Rows, FeeSummaryDto Summary)> GetLedgerAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await repository.GetLedgerAsync(Today, cancellationToken);
        var summary = await repository.GetSummaryAsync(Today, cancellationToken);

        return (rows, summary);
    }

    public async Task<Result<string>> RecordPaymentAsync(
        Guid receivedById,
        PaymentFormDto form,
        CancellationToken cancellationToken = default)
    {
        var sheet = await repository.GetSheetAsync(form.StudentFeeId, cancellationToken);

        if (sheet is null)
        {
            return Result<string>.Fail(
                Error.NotFound("fee_sheet_not_found", "That fee sheet was not found."));
        }

        var amounts = new FeeAmounts(sheet.TotalAmount, sheet.DiscountAmount, sheet.PaidAmount);
        var decision = FeeBalanceCalculator.EvaluatePayment(
            amounts, form.Amount, sheet.DueDate, Today, sheet.Status);

        if (!decision.IsValid)
        {
            return Result<string>.Fail(decision.Violations[0]);
        }

        var receipt = await repository.RecordPaymentAsync(
            new PaymentWriteModel
            {
                StudentFeeId = sheet.Id,
                Amount = form.Amount,
                Method = form.Method,
                PaidOn = form.PaidOn,
                Reference = form.Reference,
                Notes = form.Notes,
                ReceivedById = receivedById
            },
            cancellationToken);

        // A null receipt means the bank reference is already on file. Recording it again would
        // double-count the same money against the student.
        if (receipt is null)
        {
            return Result<string>.Fail(Error.Conflict(
                FeeRuleCodes.DuplicatePaymentReference,
                $"A payment with reference '{form.Reference}' has already been recorded. " +
                "Check the ledger before entering it again, or reverse the original payment."));
        }

        logger.LogInformation(
            "Payment {Receipt} recorded by {ReceivedById} against fee sheet {StudentFeeId}: {Amount:N2}.",
            receipt, receivedById, sheet.Id, form.Amount);

        return Result<string>.Success(receipt);
    }

    public async Task<Result> ReversePaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var reversed = await repository.ReversePaymentAsync(paymentId, cancellationToken);

        if (!reversed)
        {
            // Already reversed or gone. A friendly failure keeps the finance officer on the
            // page with an explanation rather than a raw error.
            return Result.Failure(
                FeeRuleCodes.PaymentAlreadyReversed,
                "That payment was already reversed, or no longer exists.");
        }

        logger.LogInformation("Payment {PaymentId} reversed by finance.", paymentId);

        return Result.Success();
    }

    public async Task<Result<decimal>> AwardScholarshipAsync(
        ScholarshipAwardFormDto form,
        CancellationToken cancellationToken = default)
    {
        var sheets = await repository.GetAwardableStudentsAsync(cancellationToken);
        var target = sheets.FirstOrDefault(s => s.StudentId == form.StudentId);

        if (target is null)
        {
            return Result<decimal>.Fail(
                Error.NotFound("fee_sheet_not_found", "That student has no fee sheet to discount."));
        }

        var options = await repository.GetScholarshipOptionsAsync(cancellationToken);
        var scholarship = options.FirstOrDefault(s => s.Id == form.ScholarshipId);

        if (scholarship is null)
        {
            return Result<decimal>.Fail(Error.Validation(
                FeeRuleCodes.ScholarshipNotActive,
                "That scholarship is not available for awarding."));
        }

        var sheet = await repository.GetSheetAsync(target.StudentFeeId, cancellationToken);

        if (sheet is null)
        {
            return Result<decimal>.Fail(
                Error.NotFound("fee_sheet_not_found", "That fee sheet was not found."));
        }

        // The same bursary cannot be awarded twice against one sheet. Caught here for a clear
        // message; the unique index on (StudentFeeId, ScholarshipId) is the real guarantee, and
        // without this check the second attempt surfaces as a raw 500.
        if (await repository.HasScholarshipAwardAsync(sheet.Id, scholarship.Id, cancellationToken))
        {
            return Result<decimal>.Fail(Error.Conflict(
                FeeRuleCodes.ScholarshipAlreadyAwarded,
                $"{scholarship.Name} has already been awarded to this student's fee sheet."));
        }

        // A percentage bursary is based on the tuition-bearing lines only, so the repository
        // supplies that portion rather than the service guessing at it.
        var tuitionPortion = await repository.GetTuitionPortionAsync(sheet.Id, cancellationToken);

        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            scholarship.Type,
            scholarship.Amount,
            scholarship.Percentage,
            scholarship.MaxAward,
            tuitionPortion,
            sheet.TotalAmount,
            sheet.DiscountAmount,
            // Passed so the cap is the unpaid remainder rather than the undiscounted total.
            // Without it a bursary could exceed what the student still owes and the excess was
            // silently swallowed by the zero floor on the balance.
            sheet.PaidAmount);

        if (violations.Count > 0)
        {
            return Result<decimal>.Fail(violations[0]);
        }

        await repository.ApplyScholarshipAsync(
            new ScholarshipAwardWriteModel
            {
                StudentFeeId = sheet.Id,
                StudentId = sheet.StudentId,
                ScholarshipId = scholarship.Id,
                AwardedAmount = award,
                AwardedOn = Today,
                Notes = form.Notes
            },
            cancellationToken);

        logger.LogInformation(
            "Scholarship {ScholarshipId} awarded {Award:N2} to student {StudentId}.",
            scholarship.Id, award, sheet.StudentId);

        return Result<decimal>.Success(award);
    }

    public async Task<(IReadOnlyList<StudentFeeOptionDto> Students, IReadOnlyList<ScholarshipOptionDto> Scholarships)>
        GetAwardOptionsAsync(CancellationToken cancellationToken = default)
        => (
            await repository.GetAwardableStudentsAsync(cancellationToken),
            await repository.GetScholarshipOptionsAsync(cancellationToken));
}