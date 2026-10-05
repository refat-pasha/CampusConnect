using System.ComponentModel.DataAnnotations;

namespace CampusConnect.Application.DTOs.Scheduling;

/// <summary>A rule violation flattened for display: a code and a readable message.</summary>
public sealed record RuleMessageDto(string Code, string Message);

/// <summary>One weekly meeting as shown on a timetable.</summary>
public sealed class ScheduleDto
{
    public Guid Id { get; init; }
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public string ClassroomCode { get; init; } = string.Empty;
    public string RoomType { get; init; } = string.Empty;
    public DayOfWeek DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
    public string TimeRange => $"{StartTime:HH\\:mm}–{EndTime:HH\\:mm}";
    /// <summary>Class length in minutes, derived from the half-open time range.</summary>
    public int DurationMinutes => (int)((EndTime - StartTime).Ticks / TimeSpan.TicksPerMinute);
}

/// <summary>Form payload for creating or moving a class slot.</summary>
public sealed class ScheduleFormDto
{
    [Required(ErrorMessage = "Course offering is required.")]
    public Guid OfferingId { get; set; }

    [Required(ErrorMessage = "Classroom is required.")]
    public Guid ClassroomId { get; set; }

    [Required(ErrorMessage = "Day is required.")]
    [Display(Name = "Day")]
    public DayOfWeek DayOfWeek { get; set; }

    [Required(ErrorMessage = "Start time is required.")]
    [Display(Name = "Start time")]
    public TimeOnly StartTime { get; set; }

    [Required(ErrorMessage = "End time is required.")]
    [Display(Name = "End time")]
    public TimeOnly EndTime { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

/// <summary>A weekly timetable grouped by day.</summary>
public sealed class TimetableDto
{
    public string Title { get; init; } = "Timetable";

    /// <summary>Only days that actually have classes, ordered Monday to Sunday.</summary>
    public IReadOnlyList<TimetableDay> Days { get; init; } = [];

    public int TotalSessions => Days.Sum(d => d.Sessions.Count);
}

public sealed class TimetableDay
{
    public DayOfWeek Day { get; init; }

    public IReadOnlyList<ScheduleDto> Sessions { get; init; } = [];
}

/// <summary>Result of a conflict check, used to show problems before saving.</summary>
public sealed class ScheduleCheckDto
{
    public bool IsValid { get; init; }

    public IReadOnlyList<RuleMessageDto> Conflicts { get; init; } = [];

    public string Summary { get; init; } = string.Empty;
}