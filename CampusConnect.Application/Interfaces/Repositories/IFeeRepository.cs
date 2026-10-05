namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Domain.Enums;

/// <summary>Fee queries resolved as SQL projections inside the data layer.</summary>
public interface IFeeRepository
{
    /// <summary>A student's fee sheets, with lines, payments and awards.</summary>
    Task<IReadOnlyList<StudentFeeDto>> GetStudentFeesAsync(
        Guid studentId,
        DateOnly today,
        CancellationToken cancellationToken = default);

    /// <summary>Every active fee sheet, for the finance ledger and reports.</summary>
    Task<IReadOnlyList<FeeLedgerRowDto>> GetLedgerAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);

    /// <summary>Billing, discount and collection totals across every active sheet.</summary>
    Task<FeeSummaryDto> GetSummaryAsync(DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>Active scholarships, for the award form.</summary>
    Task<IReadOnlyList<ScholarshipOptionDto>> GetScholarshipOptionsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Students with an issued sheet, for the award picker.</summary>
    Task<IReadOnlyList<StudentFeeOptionDto>> GetAwardableStudentsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>One sheet with everything needed to evaluate a payment.</summary>
    Task<FeeSheetSnapshot?> GetSheetAsync(
        Guid studentFeeId,
        CancellationToken cancellationToken = default);

    /// <summary>The tuition-bearing portion of a sheet, the base for percentage bursaries.</summary>
    Task<decimal> GetTuitionPortionAsync(
        Guid studentFeeId,
        CancellationToken cancellationToken = default);

    /// <summary>Records a payment and brings the sheet's paid total and status up to date.</summary>
    /// <returns>The new receipt number, or null when the reference is already used.</returns>
    Task<string?> RecordPaymentAsync(
        PaymentWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>Reverses a payment, restoring the sheet's balance.</summary>
    Task<bool> ReversePaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// <summary>Applies a scholarship award as a discount on the sheet.</summary>
    /// <returns>False when the same bursary is already awarded against that sheet.</returns>
    Task<bool> ApplyScholarshipAsync(
        ScholarshipAwardWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>True when the student already holds this bursary against the sheet.</summary>
    Task<bool> HasScholarshipAwardAsync(
        Guid studentFeeId,
        Guid scholarshipId,
        CancellationToken cancellationToken = default);
}

/// <summary>A sheet as stored, for evaluating a payment.</summary>
public sealed record FeeSheetSnapshot(
    Guid Id,
    Guid StudentId,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal PaidAmount,
    DateOnly DueDate,
    FeeStatus Status);

public sealed record ScholarshipOptionDto(
    Guid Id,
    string Name,
    string Code,
    ScholarshipType Type,
    decimal Amount,
    decimal Percentage,
    decimal? MaxAward);

public sealed record StudentFeeOptionDto(
    Guid StudentFeeId,
    Guid StudentId,
    string StudentNumber,
    string StudentName,
    decimal BalanceAmount);

/// <summary>Entity-shaped payload for recording a payment.</summary>
public sealed class PaymentWriteModel
{
    public Guid StudentFeeId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateOnly PaidOn { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public Guid? ReceivedById { get; set; }
}

/// <summary>Entity-shaped payload for applying a scholarship.</summary>
public sealed class ScholarshipAwardWriteModel
{
    public Guid StudentFeeId { get; set; }
    public Guid StudentId { get; set; }
    public Guid ScholarshipId { get; set; }
    public decimal AwardedAmount { get; set; }
    public DateOnly AwardedOn { get; set; }
    public string? Notes { get; set; }
}