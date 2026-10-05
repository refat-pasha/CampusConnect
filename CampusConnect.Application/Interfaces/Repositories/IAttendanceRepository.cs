namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Attendance;
using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;

/// <summary>
/// Attendance queries that need EF projections: rosters for a sheet, per-course summaries
/// for a student, and the class report for an offering.
/// </summary>
public interface IAttendanceRepository
{
    /// <summary>Roster of students actively registered for an offering.</summary>
    Task<IReadOnlyList<AttendanceRosterRow>> GetRosterAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Whether a session already exists for an offering on a date.</summary>
    Task<AttendanceSessionEntity?> GetSessionAsync(
        Guid offeringId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    /// <summary>Existing records for a session, so an edited sheet can be re-populated.</summary>
    Task<IReadOnlyList<AttendanceRecordSnapshot>> GetRecordsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    /// <summary>Adds or persists a session together with its records.</summary>
    Task<Guid> SaveSessionAsync(
        AttendanceSessionEntity session,
        IReadOnlyList<StudentAttendanceEntity> records,
        CancellationToken cancellationToken = default);

    /// <summary>Past sessions for an offering, newest first.</summary>
    Task<IReadOnlyList<AttendanceSessionDto>> GetSessionHistoryAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Raw per-status counts for a student in one offering.</summary>
    Task<CourseAttendanceCounts> GetCourseCountsAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Course summaries for every offering a student is registered in.</summary>
    Task<IReadOnlyList<CourseAttendanceDto>> GetStudentCoursesAsync(
        Guid studentId,
        decimal minRequired,
        CancellationToken cancellationToken = default);

    /// <summary>Attendance report for every registered student in an offering.</summary>
    Task<CourseAttendanceReportDto> GetCourseReportAsync(
        Guid offeringId,
        decimal minRequired,
        CancellationToken cancellationToken = default);

    /// <summary>Offering lookup, used to verify that a teacher owns the section.</summary>
    Task<AttendanceOfferingSnapshot?> GetOfferingAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Student lookup, used to label an attendance summary.</summary>
    Task<AttendanceStudentSnapshot?> GetStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Sessions already held for an offering, excluding any not yet marked.</summary>
    Task<int> CountSessionsAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Every offering taught by one teacher.</summary>
    Task<IReadOnlyList<AttendanceOfferingSnapshot>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);
}

/// <summary>Offering context needed to render a sheet or report header.</summary>
public sealed record AttendanceOfferingSnapshot(
    Guid Id,
    string CourseCode,
    string CourseTitle,
    string SectionCode,
    Guid TeacherId,
    string TeacherName,
    int EnrolledCount);

/// <summary>A registered student on an attendance sheet.</summary>
public sealed record AttendanceRosterRow(
    Guid RegistrationId,
    Guid StudentId,
    string StudentNumber,
    string StudentName);

/// <summary>A stored attendance record, projected flat for the sheet.</summary>
public sealed record AttendanceRecordSnapshot(Guid RegistrationId, AttendanceStatus Status, string? Remarks);

/// <summary>
/// Entity-shaped session passed to the repository for persistence. Kept as a concrete alias
/// so the Application layer does not expose EF-specific state tracking.
/// </summary>
public sealed class AttendanceSessionEntity
{
    public Guid? Id { get; set; }
    public Guid OfferingId { get; set; }
    public DateOnly SessionDate { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public Guid? ClassScheduleId { get; set; }
    public string? Notes { get; set; }
    public bool IsFinalized { get; set; }
}

/// <summary>A stored per-student record passed to the repository for persistence.</summary>
public sealed class StudentAttendanceEntity
{
    public Guid StudentId { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>Student identity, used to label an attendance summary.</summary>
public sealed record AttendanceStudentSnapshot(Guid Id, string StudentNumber, string FullName);

/// <summary>Per-status counts for one student in one course, returned from a grouped query.</summary>
public sealed record CourseAttendanceCounts(int Held, int Present, int Late, int Absent, int Excused, int NotRecorded);