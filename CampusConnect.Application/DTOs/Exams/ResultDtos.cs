namespace CampusConnect.Application.DTOs.Exams;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>One course result as the registrar and teacher see it.</summary>
public sealed class ResultRowDto
{
    public Guid ResultId { get; init; }
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public decimal AttendanceMarks { get; init; }
    public decimal AssignmentMarks { get; init; }
    public decimal MidtermMarks { get; init; }
    public decimal FinalMarks { get; init; }
    public decimal TotalPercentage { get; init; }
    public string? LetterGrade { get; init; }
    public decimal? GradePoint { get; init; }
    public ResultStatus Status { get; init; }
    public decimal Credits { get; init; }
}

/// <summary>The mark-entry grid for one course offering.</summary>
public sealed class ResultEntryDto
{
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public decimal Credits { get; init; }

    // Component maxima, editable by the teacher so a course can weight its own marks.
    public decimal AttendanceOutOf { get; init; } = 10m;
    public decimal AssignmentOutOf { get; init; } = 10m;
    public decimal MidtermOutOf { get; init; } = 20m;
    public decimal FinalOutOf { get; init; } = 60m;

    public IReadOnlyList<ResultRowDto> Rows { get; init; } = [];

    public int PendingCount => Rows.Count(r => r.Status == ResultStatus.Pending);
    public int PublishedCount => Rows.Count(r => r.Status != ResultStatus.Pending);

    /// <summary>The active scale, so the teacher can see how marks will convert.</summary>
    public string ScaleName { get; init; } = string.Empty;
}

/// <summary>One student's component marks, as posted by the mark-entry grid.</summary>
public sealed class ResultEntryLineDto
{
    [Required]
    public Guid ResultId { get; set; }

    [Range(0, 100, ErrorMessage = "Attendance marks cannot be negative.")]
    public decimal AttendanceMarks { get; set; }

    [Range(0, 100, ErrorMessage = "Assignment marks cannot be negative.")]
    public decimal AssignmentMarks { get; set; }

    [Range(0, 100, ErrorMessage = "Midterm marks cannot be negative.")]
    public decimal MidtermMarks { get; set; }

    [Range(0, 100, ErrorMessage = "Final marks cannot be negative.")]
    public decimal FinalMarks { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }
}

/// <summary>
/// Payload for saving a whole mark-entry grid in one request.
/// </summary>
/// <remarks>
/// The grid posts every student's row at once rather than one row per request. A per-row
/// form cannot wrap inputs that live in sibling <c>td</c> elements, and the earlier version
/// that tried posted stale hidden values instead — so an edited mark was silently discarded
/// while the page reported success. One form around the table makes the submitted values
/// the visible ones by construction.
/// </remarks>
public sealed class ResultEntryFormDto
{
    public Guid OfferingId { get; set; }

    public List<ResultEntryLineDto> Entries { get; set; } = [];
}

/// <summary>One published result on a student's transcript.</summary>
public sealed class TranscriptRowDto
{
    public Guid ResultId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string SemesterName { get; init; } = string.Empty;
    public decimal Credits { get; init; }
    public decimal TotalPercentage { get; init; }
    public string? LetterGrade { get; init; }
    public decimal? GradePoint { get; init; }
    public ResultStatus Status { get; init; }
    public bool IsPass { get; init; }
}

/// <summary>A semester's worth of results, grouped for the transcript view.</summary>
public sealed class TranscriptSemesterDto
{
    public string SemesterName { get; init; } = string.Empty;
    public string SemesterCode { get; init; } = string.Empty;
    public IReadOnlyList<TranscriptRowDto> Rows { get; init; } = [];

    public decimal? SemesterGpa { get; init; }
    public decimal AttemptedCredits { get; init; }
    public decimal EarnedCredits { get; init; }
}

/// <summary>A student's full transcript.</summary>
public sealed class TranscriptDto
{
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public string ProgramName { get; init; } = string.Empty;
    public string DepartmentName { get; init; } = string.Empty;

    public IReadOnlyList<TranscriptSemesterDto> Semesters { get; init; } = [];

    public decimal? CumulativeGpa { get; init; }
    public decimal AttemptedCredits { get; init; }
    public decimal EarnedCredits { get; init; }
    public decimal TotalCreditsRequired { get; init; }

    /// <summary>
    /// Share of the degree completed, 0-100. Null until at least one result is published,
    /// because an empty transcript must not read as "0% complete".
    /// </summary>
    public decimal? CompletionPercentage { get; init; }
}