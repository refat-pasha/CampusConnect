namespace CampusConnect.Domain.Enums;

/// <summary>
/// How one student was recorded for one class meeting.
/// </summary>
/// <remarks>
/// Late and Excused are deliberately distinct from Present: both count as "attended" for
/// percentage purposes, but an examiner or the registrar needs to tell them apart when a
/// student disputes a record or asks for an excused absence to be applied.
/// </remarks>
public enum AttendanceStatus
{
    /// <summary>No record captured yet for this session. Treated as unaccounted, not absent.</summary>
    NotRecorded = 1,

    Present = 2,

    Absent = 3,

    /// <summary>Attended but arrived after the start. Counts as attended.</summary>
    Late = 4,

    /// <summary>Absent with an approved reason. Excluded from the percentage denominator.</summary>
    Excused = 5
}

/// <summary>
/// How a student's attendance compares with the institution's required threshold.
/// </summary>
public enum AttendanceStanding
{
    /// <summary>No classes recorded yet, so no standing can be computed.</summary>
    Undetermined = 0,

    Safe = 1,

    /// <summary>Below the warning threshold but still above the bar.</summary>
    AtRisk = 2,

    /// <summary>Below the minimum required to sit an exam in this course.</summary>
    Critical = 3
}