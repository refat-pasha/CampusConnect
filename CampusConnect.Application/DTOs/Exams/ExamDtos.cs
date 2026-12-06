namespace CampusConnect.Application.DTOs.Exams;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>An exam as a teacher or scheduler sees it.</summary>
public sealed class ExamDto
{
    public Guid Id { get; init; }
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public ExamType ExamType { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public string TimeRange { get; init; } = string.Empty;
    public int DurationMinutes => EndsAt > StartsAt ? (int)(EndsAt - StartsAt).TotalMinutes : 0;
    public string? ClassroomCode { get; init; }
    public string? InvigilatorName { get; init; }
    public ExamStatus Status { get; init; }
    public bool RequiresAttendanceEligibility { get; init; }

    /// <summary>Only students meeting the attendance bar may sit. Set when the student cannot.</summary>
    public bool RequiresEligibility { get; init; }
}

/// <summary>Create or edit payload for an exam.</summary>
public sealed class ExamFormDto
{
    public Guid? Id { get; set; }

    [Required]
    public Guid OfferingId { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [Display(Name = "Title")]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = null!;

    [Display(Name = "Type")]
    public ExamType ExamType { get; set; } = ExamType.Final;

    [Required]
    [Display(Name = "Starts at")]
    public DateTime StartsAt { get; set; }

    [Required]
    [Display(Name = "Ends at")]
    public DateTime EndsAt { get; set; }

    [Display(Name = "Room")]
    public Guid? ClassroomId { get; set; }

    [Display(Name = "Invigilator")]
    public Guid? InvigilatorId { get; set; }

    [Display(Name = "Require attendance eligibility")]
    public bool RequiresAttendanceEligibility { get; set; } = true;

    [Display(Name = "Status")]
    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    [StringLength(500)]
    public string? Notes { get; set; }
}

/// <summary>An exam on a student's timetable.</summary>
public sealed class StudentExamDto
{
    public Guid ExamId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string CourseCode { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public ExamType ExamType { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public string TimeRange { get; init; } = string.Empty;
    public string? ClassroomCode { get; init; }
    public bool IsEligible { get; init; } = true;
    public string EligibilityMessage { get; init; } = string.Empty;

    public bool IsUpcoming(DateTime now) => StartsAt > now;
}

/// <summary>A student's published exam timetable.</summary>
public sealed class StudentExamListDto
{
    public IReadOnlyList<StudentExamDto> Exams { get; init; } = [];

    public int UpcomingCount => Exams.Count(e => e.IsUpcoming(DateTime.Now));
    public int IneligibleCount => Exams.Count(e => !e.IsEligible);
}