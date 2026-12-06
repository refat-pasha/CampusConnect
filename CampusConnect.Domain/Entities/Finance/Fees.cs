namespace CampusConnect.Domain.Entities.Finance;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// A priced list of fee items for one intake — the template a student's fee sheet is built from.
/// </summary>
/// <remarks>
/// Kept separate from <see cref="StudentFee"/> so a sheet is a snapshot. Changing the published
/// structure next semester must not retroactively alter what a student owed last semester.
/// </remarks>
public class FeeStructure : SoftDeletableEntity
{
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    /// <summary>Program this prices. Null prices any program (a university-wide levy).</summary>
    public Guid? ProgramId { get; set; }

    /// <summary>Academic year, e.g. "2026". Text so "2026-27" fits too.</summary>
    public string AcademicYear { get; set; } = null!;

    /// <summary>One active structure per program, enforced by a filtered unique index.</summary>
    public bool IsActive { get; set; } = true;

    public ICollection<FeeItem> Items { get; set; } = new List<FeeItem>();

    public Academics.Program? Program { get; set; }
}

/// <summary>One chargeable line on a fee structure.</summary>
public class FeeItem : SoftDeletableEntity
{
    public Guid FeeStructureId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public decimal Amount { get; set; }

    public FeeCategory Category { get; set; } = FeeCategory.Tuition;

    /// <summary>Optional items are selectable extras (hostel place, bus pass).</summary>
    public bool IsOptional { get; set; }

    /// <summary>
    /// Whether tuition scholarships may waive this item. Lab and activity fees are usually not
    /// covered by a bursary, and silently waiving them would lose the university money.
    /// </summary>
    public bool IsTuitionWaivable { get; set; } = true;

    public FeeStructure FeeStructure { get; set; } = null!;
}
/// <summary>
/// A student's fee sheet for one fee structure: the itemised bill, what has been paid, and the
/// resulting status.
/// </summary>
/// <remarks>
/// Every monetary figure is <see cref="decimal"/>. Money in binary floating point drifts by
/// fractions of a cent, and a balance that disagrees with the sum of its payments is a
/// reconciliation problem for the finance office.
/// </remarks>
public class StudentFee : SoftDeletableEntity
{
    public Guid StudentId { get; set; }

    public Guid FeeStructureId { get; set; }

    /// <summary>Sum of every item on the sheet, mandatory and optional.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Amount waived by scholarship. Reduces what is collectible.</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Sum of recorded (non-reversed) payments.</summary>
    public decimal PaidAmount { get; set; }

    public DateOnly DueDate { get; set; }

    public FeeStatus Status { get; set; } = FeeStatus.Unpaid;

    /// <summary>Set when finance notes something about the sheet.</summary>
    public string? Notes { get; set; }

    /// <summary>
    /// What is still collectible: total less discounts and payments. Never negative — a return
    /// or adjustment is a separate transaction, not a negative balance.
    /// </summary>
    public decimal BalanceAmount => Math.Max(0m, TotalAmount - DiscountAmount - PaidAmount);

    /// <summary>True when something is still owed and the due date has passed.</summary>
    public bool IsOverdue(DateOnly today) => BalanceAmount > 0m && DueDate < today;

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public People.Student Student { get; set; } = null!;

    public FeeStructure FeeStructure { get; set; } = null!;

    /// <summary>
    /// Status derived from the amounts rather than assigned by a caller, so it cannot drift out
    /// of step with the money. See <c>FeeBalanceCalculator</c>.
    /// </summary>
    public FeeStatus RecomputeStatus()
    {
        if (Status == FeeStatus.Cancelled)
        {
            return Status;
        }

        if (TotalAmount > 0m && DiscountAmount >= TotalAmount)
        {
            return FeeStatus.Waived;
        }

        if (PaidAmount <= 0m)
        {
            return FeeStatus.Unpaid;
        }

        return PaidAmount >= TotalAmount - DiscountAmount ? FeeStatus.Paid : FeeStatus.PartiallyPaid;
    }
}
/// <summary>
/// One payment against a fee sheet, with the receipt it produced.
/// </summary>
/// <remarks>
/// Soft-deletable rather than removable: finance records are audit evidence, and a mistaken
/// payment is reversed (see <see cref="PaymentStatus.Reversed"/>) rather than deleted.
/// </remarks>
public class Payment : SoftDeletableEntity
{
    public Guid StudentFeeId { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    public DateOnly PaidOn { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Recorded;

    /// <summary>Bank reference, cheque number or gateway transaction id.</summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Finance officer who took the money. A plain id, not a navigation: the application user
    /// lives in the Identity namespace owned by Infrastructure, which Domain must not reference.
    /// </summary>
    public Guid? ReceivedById { get; set; }

    /// <summary>
    /// Unique human-quotable receipt reference, e.g. "RCP-2026-000042". Assigned when the
    /// payment is recorded, never supplied by the caller: a receipt number the payer chooses
    /// is not evidence the university issued it.
    /// </summary>
    public string ReceiptNumber { get; set; } = null!;

    public string? Notes { get; set; }

    public StudentFee StudentFee { get; set; } = null!;
}

/// <summary>A bursary or scholarship that can be awarded to a student.</summary>
public class Scholarship : SoftDeletableEntity
{
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public ScholarshipType Type { get; set; } = ScholarshipType.Amount;

    /// <summary>Fixed award, used when <see cref="Type"/> is Amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Percentage of the tuition portion, used when Type is TuitionPercentage.</summary>
    public decimal Percentage { get; set; }

    /// <summary>Cap on how much this scholarship may ever award per student.</summary>
    public decimal? MaxAward { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Description { get; set; }
}

/// <summary>
/// A scholarship awarded to one student, applying a discount to one fee sheet.
/// </summary>
/// <remarks>
/// Separate from <see cref="StudentFee.DiscountAmount"/> so the reason for a discount survives.
/// A student disputing a charge needs to know a bursary produced it.
/// </remarks>
public class StudentScholarship : SoftDeletableEntity
{
    public Guid StudentId { get; set; }

    public Guid ScholarshipId { get; set; }

    public Guid StudentFeeId { get; set; }

    public decimal AwardedAmount { get; set; }

    public DateOnly AwardedOn { get; set; }

    /// <summary>Revoked awards stop reducing the balance but are kept for audit.</summary>
    public bool IsRevoked { get; set; }

    public string? Notes { get; set; }

    public People.Student Student { get; set; } = null!;

    public Scholarship Scholarship { get; set; } = null!;

    public StudentFee StudentFee { get; set; } = null!;
}