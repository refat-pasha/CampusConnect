namespace CampusConnect.Domain.Entities.Academics;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// A scheduled exam for one course offering: when, where, how long, and who invigils.
/// </summary>
/// <remarks>
/// Separate from the result so that scheduling (Phase 8) and marking are independent: an
/// exam can be scheduled months before a single mark is entered.
/// </remarks>
public class Exam : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    public string Title { get; set; } = null!;

    public ExamType ExamType { get; set; } = ExamType.Final;

    public DateTime StartsAt { get; set; }

    public DateTime EndsAt { get; set; }

    /// <summary>Room the exam is held in. Null when it is not yet allocated.</summary>
    public Guid? ClassroomId { get; set; }

    /// <summary>Staff member supervising. Null when not yet assigned.</summary>
    public Guid? InvigilatorId { get; set; }

    /// <summary>
    /// Whether only students meeting the attendance requirement may sit this exam. Kept on the
    /// exam so the rule is configurable per sitting rather than global.
    /// </summary>
    public bool RequiresAttendanceEligibility { get; set; } = true;

    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    public string? Notes { get; set; }

    // Navigation
    public CourseOffering Offering { get; set; } = null!;

    public Classroom? Classroom { get; set; }

    public People.Teacher? Invigilator { get; set; }

    /// <summary>Length in minutes, shown on the student timetable.</summary>
    public int DurationMinutes => EndsAt > StartsAt ? (int)(EndsAt - StartsAt).TotalMinutes : 0;
}