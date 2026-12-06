namespace CampusConnect.Application.DTOs.Fees;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>One line on a student's fee sheet.</summary>
public sealed class FeeLineDto
{
    public Guid FeeItemId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public FeeCategory Category { get; init; }
    public bool IsOptional { get; init; }
    public bool IsTuitionWaivable { get; init; }
}

/// <summary>A student's fee sheet: the itemised bill, the balance and the payment history.</summary>
public sealed class StudentFeeDto
{
    public Guid StudentFeeId { get; init; }
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public string StructureName { get; init; } = string.Empty;
    public string AcademicYear { get; init; } = string.Empty;

    public decimal TotalAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal BalanceAmount { get; init; }

    public DateOnly DueDate { get; init; }
    public FeeStatus Status { get; init; }
    public bool IsOverdue { get; init; }
    public int DaysOverdue { get; init; }

    public IReadOnlyList<FeeLineDto> Lines { get; init; } = [];
    public IReadOnlyList<PaymentDto> Payments { get; init; } = [];
    public IReadOnlyList<StudentScholarshipDto> Scholarships { get; init; } = [];
}

/// <summary>One recorded payment.</summary>
public sealed class PaymentDto
{
    public Guid PaymentId { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public DateOnly PaidOn { get; init; }
    public PaymentStatus Status { get; init; }
    public string? Reference { get; init; }
    public string? Notes { get; init; }

    /// <summary>Unique, human-quotable receipt reference, e.g. "RCP-2026-000042".</summary>
    public string ReceiptNumber { get; init; } = string.Empty;
}

/// <summary>A scholarship awarded to a student.</summary>
public sealed class StudentScholarshipDto
{
    public Guid AwardId { get; init; }
    public Guid ScholarshipId { get; init; }
    public string ScholarshipName { get; init; } = string.Empty;
    public decimal AwardedAmount { get; init; }
    public DateOnly AwardedOn { get; init; }
    public bool IsRevoked { get; init; }
}

/// <summary>Everything the student fee screen renders.</summary>
public sealed class StudentFeePageDto
{
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;

    public IReadOnlyList<StudentFeeDto> Sheets { get; init; } = [];

    /// <summary>Total billed across every sheet, before discounts and payments.</summary>
    public decimal TotalBilled { get; init; }

    /// <summary>
    /// Outstanding balance across every sheet, floored at zero per sheet.
    /// <para>
    /// Deliberately named for what it is: the amount still owed, which is <em>not</em>
    /// <c>TotalBilled − TotalDiscounted − TotalPaid</c> once any sheet is over-covered.
    /// </para>
    /// </summary>
    public decimal TotalOwed { get; init; }

    public decimal TotalPaid { get; init; }
    public decimal TotalDiscounted { get; init; }

    /// <summary>True when any sheet is past its due date with money outstanding.</summary>
    public bool HasOverdue => Sheets.Any(s => s.IsOverdue);
}

/// <summary>Payload for recording a payment against a fee sheet.</summary>
public sealed class PaymentFormDto
{
    [Required]
    public Guid StudentFeeId { get; set; }

    [Range(0.01, 100_000_000, ErrorMessage = "Enter a payment amount greater than zero.")]
    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    public DateOnly PaidOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [StringLength(100)]
    public string? Reference { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

/// <summary>Payload for awarding a scholarship to a student.</summary>
public sealed class ScholarshipAwardFormDto
{
    [Required]
    public Guid StudentId { get; set; }

    [Required]
    public Guid ScholarshipId { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

/// <summary>One row on the finance collection list.</summary>
public sealed class FeeLedgerRowDto
{
    public Guid StudentFeeId { get; init; }
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public string StructureName { get; init; } = string.Empty;
    public decimal TotalAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal BalanceAmount { get; init; }
    public DateOnly DueDate { get; init; }
    public FeeStatus Status { get; init; }
    public bool IsOverdue { get; init; }
}

/// <summary>Collection and outstanding totals for the finance dashboard.</summary>
public sealed class FeeSummaryDto
{
    public int SheetCount { get; init; }
    public int StudentCount { get; init; }
    public decimal TotalBilled { get; init; }
    public decimal TotalDiscounted { get; init; }
    public decimal TotalCollected { get; init; }
    public decimal TotalOutstanding { get; init; }
    public int OverdueCount { get; init; }

    /// <summary>Share of the net bill collected so far, 0-100.</summary>
    public decimal CollectionRate => TotalBilled + TotalDiscounted <= 0m
        ? 0m
        : Math.Round(TotalCollected * 100m / (TotalBilled - TotalDiscounted), 1);
}