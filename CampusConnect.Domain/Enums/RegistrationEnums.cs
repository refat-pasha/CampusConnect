namespace CampusConnect.Domain.Enums;

/// <summary>Lifecycle of a student's enrollment in a course offering.</summary>
public enum RegistrationStatus
{
    /// <summary>Active enrollment; the student is attending and will be graded.</summary>
    Registered = 1,

    /// <summary>Removed during the add/drop window. The seat is released for others.</summary>
    Dropped = 2,

    /// <summary>Semester finished and the student was graded.</summary>
    Completed = 3,

    /// <summary>Semester finished without a passing grade. Counts as an attempt.</summary>
    Failed = 4,

    /// <summary>Offering was full; the student is queued for a seat if one frees up.</summary>
    Waitlisted = 5
}