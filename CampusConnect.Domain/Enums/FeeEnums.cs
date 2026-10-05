namespace CampusConnect.Domain.Enums;

/// <summary>What a fee line item is for. Categories let reports group charges.</summary>
public enum FeeCategory
{
    Tuition = 1,
    Registration = 2,
    Laboratory = 3,
    Library = 4,
    Transport = 5,
    Accommodation = 6,
    Examination = 7,
    Other = 8
}

/// <summary>
/// Payment state of a student's fee sheet. Derived from totals, never set by hand.
/// </summary>
public enum FeeStatus
{
    /// <summary>Nothing paid yet and nothing waived.</summary>
    Unpaid = 1,

    /// <summary>Some, but not all, of the net amount has been paid.</summary>
    PartiallyPaid = 2,

    /// <summary>The net amount is settled.</summary>
    Paid = 3,

    /// <summary>The whole amount was covered by scholarship, so nothing is collectible.</summary>
    Waived = 4,

    /// <summary>Voided by finance; excluded from every report.</summary>
    Cancelled = 5
}

/// <summary>How money reached the finance office.</summary>
public enum PaymentMethod
{
    Cash = 1,
    Cheque = 2,
    BankTransfer = 3,
    Card = 4,
    OnlineGateway = 5,
    MobileMoney = 6
}

/// <summary>Whether a payment has been undone by finance.</summary>
public enum PaymentStatus
{
    Recorded = 1,

    /// <summary>Reversed. Kept for the audit trail, excluded from totals.</summary>
    Reversed = 2
}

/// <summary>How a scholarship reduces what a student owes.</summary>
public enum ScholarshipType
{
    /// <summary>Waives a fixed amount, applied to tuition-bearing items first.</summary>
    Amount = 1,

    /// <summary>Waives a percentage of the eligible (usually tuition) portion.</summary>
    TuitionPercentage = 2,

    /// <summary>Covers the whole fee sheet.</summary>
    FullWaiver = 3
}