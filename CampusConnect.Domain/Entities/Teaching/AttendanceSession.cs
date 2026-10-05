namespace CampusConnect.Domain.Entities.Teaching;

using CampusConnect.Domain.Common;

/// <summary>
/// One class meeting for a course offering on a specific date. Teachers take attendance
/// against a session rather than against a date, because a section can meet twice in one day
/// (a lecture and a lab) and each is a separate obligation.
/// </summary>
public class AttendanceSession : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    /// <summary>
    /// The calendar day the session belongs to, stored as a date rather than a timestamp so
    /// a session cannot silently drift across midnight and into the wrong day.
    /// </summary>
    public DateOnly SessionDate { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    /// <summary>Which of the offering's weekly meetings this session represents.</summary>
    public Guid? ClassScheduleId { get; set; }

    /// <summary>Free-text note, e.g. "class started late due to the previous over-run".</summary>
    public string? Notes { get; set; }

    /// <summary>Set once the sheet is finalised, which locks it against later edits.</summary>
    public bool IsFinalized { get; set; }

    // Navigation
    public Academics.CourseOffering Offering { get; set; } = null!;

    public Academics.ClassSchedule? ClassSchedule { get; set; }

    public ICollection<StudentAttendance> Records { get; set; } = new List<StudentAttendance>();

    /// <summary>Session length in minutes, shown on the teacher's sheet header.</summary>
    public int DurationMinutes =>
        EndTime > StartTime ? (int)(EndTime - StartTime).TotalMinutes : 0;
}