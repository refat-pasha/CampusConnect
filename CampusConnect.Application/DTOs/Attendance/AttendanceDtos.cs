namespace CampusConnect.Application.DTOs.Attendance;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>One row on a teacher's attendance sheet.</summary>
public sealed class AttendanceSheetRowDto
{
    public Guid RegistrationId { get; init; }
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;

    /// <summary>Status already recorded for this session, if the sheet was saved before.</summary>
    public AttendanceStatus Status { get; init; } = AttendanceStatus.NotRecorded;

    public string? Remarks { get; init; }

    /// <summary>The student's attendance percentage for the whole course, for context.</summary>
    public decimal CoursePercentage { get; init; }
}

/// <summary>The teacher's sheet for one session: the session, the roster, and prior attendance.</summary>
public sealed class AttendanceSheetDto
{
    public Guid SessionId { get; init; }
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public DateOnly SessionDate { get; init; }
    public string TimeRange { get; init; } = string.Empty;

    /// <summary>Set when the session already exists and may be edited.</summary>
    public bool Exists { get; init; }

    public bool IsFinalized { get; init; }

    public IReadOnlyList<AttendanceSheetRowDto> Rows { get; init; } = [];

    /// <summary>Classes held for this offering so far, before this session.</summary>
    public int SessionsHeld { get; init; }
}

/// <summary>Payload used to record one student's status for one session.</summary>
public sealed class AttendanceEntryDto
{
    [Required]
    public Guid RegistrationId { get; set; }

    [Required]
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    public string? Remarks { get; set; }
}

/// <summary>Payload used to save a whole attendance sheet in one request.</summary>
public sealed class AttendanceSheetFormDto
{
    [Required]
    public Guid SessionId { get; set; }

    [Required]
    public Guid OfferingId { get; set; }

    [Required]
    public DateOnly SessionDate { get; set; }

    [Required]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required]
    public TimeOnly EndTime { get; set; } = new(10, 30);

    public Guid? ClassScheduleId { get; set; }

    public string? Notes { get; set; }

    /// <summary>Finalizing locks the sheet, so the flag is opt-in on the form.</summary>
    public bool IsFinalized { get; set; }

    public List<AttendanceEntryDto> Entries { get; set; } = [];
}

/// <summary>One course's attendance summary for one student.</summary>
public sealed class CourseAttendanceDto
{
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public int Held { get; init; }
    public int Attended { get; init; }
    public int Absent { get; init; }
    public int Late { get; init; }
    public int Excused { get; init; }
    public decimal Percentage { get; init; }
    public AttendanceStanding Standing { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>A student's attendance across every registered course.</summary>
public sealed class StudentAttendanceSummaryDto
{
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public IReadOnlyList<CourseAttendanceDto> Courses { get; init; } = [];

    /// <summary>
    /// Course-weighted overall percentage. Courses are weighted by how many sessions were
    /// held, so a course met once does not distort a semester of daily classes.
    /// </summary>
    public decimal OverallPercentage { get; init; }

    /// <summary>Courses currently at or below the minimum requirement.</summary>
    public int AtRiskCourses { get; init; }

    public int TotalSessionsHeld { get; init; }

    public bool HasWarnings => AtRiskCourses > 0;
}

/// <summary>A past session in the offering's history, for the teacher and student views.</summary>
public sealed class AttendanceSessionDto
{
    public Guid SessionId { get; init; }
    public DateOnly SessionDate { get; init; }
    public string TimeRange { get; init; } = string.Empty;
    public bool IsFinalized { get; init; }
    public int MarkedCount { get; init; }
    public int PresentCount { get; init; }
    public int AbsentCount { get; init; }
}

/// <summary>Per-course attendance for every student in a section. The teacher's report.</summary>
public sealed class CourseAttendanceReportDto
{
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public int SessionsHeld { get; init; }
    public IReadOnlyList<StudentAttendanceReportRowDto> Students { get; init; } = [];
}

public sealed class StudentAttendanceReportRowDto
{
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public int Held { get; init; }
    public int Attended { get; init; }
    public decimal Percentage { get; init; }
    public AttendanceStanding Standing { get; init; }
    public string Message { get; init; } = string.Empty;

    /// <summary>Longest run of consecutive absences, which catches disengagement early.</summary>
    public int LongestAbsenceStreak { get; init; }
}