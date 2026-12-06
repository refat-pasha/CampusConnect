namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Rule identifiers for finance.</summary>
public static class FeeRuleCodes
{
    public const string PaymentExceedsBalance = "payment_exceeds_balance";
    public const string PaymentNotPositive = "payment_not_positive";
    public const string NothingOutstanding = "nothing_outstanding";
    public const string NoActiveFeeStructure = "no_active_fee_structure";
    public const string FeeStructureAlreadyIssued = "fee_structure_already_issued";
    public const string ScholarshipNotActive = "scholarship_not_active";
    public const string ScholarshipExceedsTuition = "scholarship_exceeds_tuition";
    public const string ScholarshipAlreadyAwarded = "scholarship_already_awarded";
    public const string ScholarshipPercentageTooHigh = "scholarship_percentage_too_high";
    public const string PaymentAlreadyReversed = "payment_already_reversed";
    public const string DuplicatePaymentReference = "duplicate_payment_reference";
}

/// <summary>One money input for a balance computation.</summary>
public sealed record FeeAmounts(decimal Total, decimal Discount, decimal Paid);

/// <summary>What the calculator decided, with the figures it derived.</summary>
public sealed record FeeBalanceResult(
    decimal Balance,
    FeeStatus Status,
    bool IsOverdue,
    IReadOnlyList<Error> Violations)
{
    public bool IsValid => Violations.Count == 0;
}

/// <summary>
/// Fee arithmetic and payment rules. Pure and static like every other engine here: the totals
/// and today's date arrive as values, so the balance boundary is unit-testable.
/// </summary>
public static class FeeBalanceCalculator
{
    /// <summary>
    /// What the student still owes: total less discount and payments, floored at zero.
    /// </summary>
    /// <remarks>
    /// Flooring at zero matters. A negative balance would display as "you owe −5,000", implying
    /// the university owes the student. A refund is a separate transaction with its own
    /// approval, not an artefact of arithmetic.
    /// </remarks>
    public static decimal Balance(decimal total, decimal discount, decimal paid)
        => Math.Max(0m, total - discount - paid);

    /// <summary>Total the student owes before any discount.</summary>
    public static decimal NetPayable(decimal total, decimal discount)
        => Math.Max(0m, total - discount);

    /// <summary>
    /// Status derived from the money rather than tracked separately, so a status can never
    /// disagree with the payments that justify it.
    /// </summary>
    public static FeeStatus StatusFor(decimal total, decimal discount, decimal paid)
    {
        if (total > 0m && discount >= total)
        {
            return FeeStatus.Waived;
        }

        if (paid <= 0m)
        {
            return FeeStatus.Unpaid;
        }

        return paid >= NetPayable(total, discount) ? FeeStatus.Paid : FeeStatus.PartiallyPaid;
    }

    /// <summary>Evaluates a whole fee sheet: balance, status and overdue in one pass.</summary>
    public static FeeBalanceResult Evaluate(FeeAmounts amounts, DateOnly dueDate, DateOnly today)
    {
        var balance = Balance(amounts.Total, amounts.Discount, amounts.Paid);
        var status = StatusFor(amounts.Total, amounts.Discount, amounts.Paid);

        return new FeeBalanceResult(balance, status, balance > 0m && dueDate < today, []);
    }
    /// <summary>
    /// Checks a proposed payment against the outstanding balance.
    /// </summary>
    /// <remarks>
    /// Overpayment is rejected rather than clamped. Silently reducing a 60,000 payment to the
    /// 25,000 balance loses 35,000 with no record, and the finance officer — the one person who
    /// can see the intent — is the one who needs to be told.
    /// </remarks>
    public static FeeBalanceResult EvaluatePayment(
        FeeAmounts amounts,
        decimal proposedAmount,
        DateOnly dueDate,
        DateOnly today,
        FeeStatus currentStatus = FeeStatus.Unpaid)
    {
        var violations = new List<Error>();
        var balance = Balance(amounts.Total, amounts.Discount, amounts.Paid);

        if (proposedAmount <= 0m)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.PaymentNotPositive,
                "A payment must be greater than zero."));

            return new FeeBalanceResult(balance, currentStatus, false, violations);
        }

        // A cancelled sheet is not collectible, whatever its arithmetic suggests.
        if (currentStatus == FeeStatus.Cancelled)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.NothingOutstanding,
                "This fee sheet has been cancelled and cannot take payments."));

            return new FeeBalanceResult(balance, currentStatus, false, violations);
        }

        if (balance <= 0m)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.NothingOutstanding,
                "Nothing is outstanding on this fee sheet."));

            return new FeeBalanceResult(balance, currentStatus, false, violations);
        }

        if (proposedAmount > balance)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.PaymentExceedsBalance,
                $"A payment of {proposedAmount:N2} exceeds the outstanding balance of {balance:N2}. " +
                "Record the exact amount, or award a scholarship first."));

            return new FeeBalanceResult(balance, currentStatus, false, violations);
        }

        var updated = new FeeAmounts(amounts.Total, amounts.Discount, amounts.Paid + proposedAmount);
        var result = Evaluate(updated, dueDate, today);

        return new FeeBalanceResult(result.Balance, result.Status, result.IsOverdue, violations);
    }
    /// <summary>
    /// Works out what a scholarship waives.
    /// </summary>
    /// <remarks>
    /// A percentage bursary is capped at the tuition portion it is allowed to cover. Awarding
    /// 20% of a 50,000 sheet when only 40,000 is tuition-bearing would waive 10,000 of lab
    /// fees the bursary was never meant to fund.
    /// </remarks>
    public static decimal AwardFor(
        ScholarshipType type,
        decimal amount,
        decimal percentage,
        decimal? maxAward,
        decimal tuitionPortion,
        decimal total)
    {
        var award = type switch
        {
            ScholarshipType.Amount => amount,
            ScholarshipType.TuitionPercentage => tuitionPortion * (percentage / 100m),
            ScholarshipType.FullWaiver => total,
            _ => 0m
        };

        award = Math.Min(award, total);

        if (maxAward is { } cap)
        {
            award = Math.Min(award, cap);
        }

        return Math.Round(award, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Validates a proposed award, returning the amount that would be applied.
    /// <para>
    /// <paramref name="alreadyPaid"/> participates in the cap and must not be omitted. Capping
    /// at <c>total − alreadyDiscounted</c> alone lets an award exceed what the student still
    /// owes: on a 50,000 sheet with 20,000 already paid, a 40,000 bursary passed the old check
    /// and was applied in full. The balance floors at zero, so the 10,000 over-coverage simply
    /// vanished — no credit record, no refund, and the sheet read as fully Paid while the
    /// institution owed the student money.
    /// </para>
    /// </summary>
    public static (decimal Award, IReadOnlyList<Error> Violations) EvaluateScholarship(
        ScholarshipType type,
        decimal amount,
        decimal percentage,
        decimal? maxAward,
        decimal tuitionPortion,
        decimal total,
        decimal alreadyDiscounted,
        decimal alreadyPaid = 0m)
    {
        var violations = new List<Error>();

        if (type == ScholarshipType.TuitionPercentage && (percentage <= 0m || percentage > 100m))
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.ScholarshipPercentageTooHigh,
                "A percentage scholarship must be between 0 and 100."));

            return (0m, violations);
        }

        // A bursary cannot discount past what is still unpaid, or the balance would go negative
        // and the waiver would appear to have created a refund. Anything already paid has left
        // the outstanding amount, so it reduces the headroom exactly as a discount does.
        var remaining = Math.Max(0m, total - alreadyDiscounted - alreadyPaid);

        if (remaining <= 0m)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.NothingOutstanding,
                "This fee sheet is already fully discounted."));

            return (0m, violations);
        }

        var award = AwardFor(type, amount, percentage, maxAward, tuitionPortion, remaining);

        if (award <= 0m)
        {
            violations.Add(Error.Validation(
                FeeRuleCodes.ScholarshipExceedsTuition,
                "This scholarship works out to zero on this fee sheet."));

            return (0m, violations);
        }

        return (award, violations);
    }
}