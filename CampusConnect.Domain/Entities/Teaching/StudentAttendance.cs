namespace CampusConnect.Domain.Entities.Teaching;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// One student's attendance for one session. Separate from the session so that a sheet is
/// never stored as a blob: each student's record is queryable, which is what makes a
/// per-course percentage a single grouped query rather than a scan in application code.
/// </summary>
public class StudentAttendance : SoftDeletableEntity
{
    public Guid SessionId { get; set; }

    public Guid StudentId { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.NotRecorded;

    /// <summary>Optional teacher remark, e.g. "medical note accepted".</summary>
    public string? Remarks { get; set; }

    // Navigation
    public AttendanceSession Session { get; set; } = null!;

    public People.Student Student { get; set; } = null!;

    /// <summary>
    /// Whether this record counts in the percentage denominator. An excused absence is
    /// approved, so counting it as a plain absence would punish the student for a reason the
    /// institution has already accepted.
    /// </summary>
    public bool CountsTowardsPercentage => Status != AttendanceStatus.Excused;

    /// <summary>Whether this record represents the student actually being there.</summary>
    public bool CountsAsAttended =>
        Status is AttendanceStatus.Present or AttendanceStatus.Late;
}