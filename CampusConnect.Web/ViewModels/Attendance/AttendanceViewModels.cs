namespace CampusConnect.Web.ViewModels.Attendance;

using CampusConnect.Application.DTOs.Attendance;

/// <summary>
/// The student's own attendance page. Carries the configured minimum alongside the summary
/// so the view can explain the threshold without reaching into configuration itself.
/// </summary>
public sealed class StudentAttendanceViewModel
{
    public StudentAttendanceSummaryDto Summary { get; set; } = new();

    /// <summary>Percentage required to sit an exam, from AttendancePolicy.</summary>
    public decimal MinimumRequired { get; set; }
}

/// <summary>The teacher's attendance landing page: their sections and a date picker.</summary>
public sealed class AttendanceIndexViewModel
{
    public DateOnly SelectedDate { get; set; }

    public IReadOnlyList<AttendanceSectionViewModel> Sections { get; set; } =
        new List<AttendanceSectionViewModel>();
}

/// <summary>One of the teacher's sections, with its roster size and session count.</summary>
public sealed class AttendanceSectionViewModel
{
    public Guid OfferingId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionCode { get; set; } = string.Empty;
    public int EnrolledCount { get; set; }
    public int SessionsHeld { get; set; }
    public DateOnly SheetDate { get; set; }
}

/// <summary>The markable sheet, plus the session history shown alongside it.</summary>
public sealed class AttendanceSheetViewModel
{
    public AttendanceSheetDto Sheet { get; set; } = new();

    public AttendanceSheetFormDto Form { get; set; } = new();

    public IReadOnlyList<AttendanceSessionDto> History { get; set; } = [];
}