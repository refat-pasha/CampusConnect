namespace CampusConnect.Application.DTOs.Assignments;

using CampusConnect.Domain.Enums;

/// <summary>One student's submission as a teacher sees it in the grading list.</summary>
public sealed class SubmissionRowDto
{
    public Guid SubmissionId { get; init; }
    public Guid StudentId { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public SubmissionStatus Status { get; init; }
    public DateTime? SubmittedAt { get; init; }
    public string OriginalFileName { get; init; } = string.Empty;
    public decimal? MarksAwarded { get; init; }
    public decimal? Percentage { get; init; }
    public string? Feedback { get; init; }
}

/// <summary>The teacher's grading screen for one assignment.</summary>
public sealed class AssignmentGradingDto
{
    public AssignmentDto Assignment { get; init; } = new();
    public IReadOnlyList<SubmissionRowDto> Rows { get; init; } = [];

    public int GradedCount => Rows.Count(r => r.Status == SubmissionStatus.Graded);
    public int PendingCount => Rows.Count(r => r.Status != SubmissionStatus.Graded);

    /// <summary>Mean of the graded percentages, or null when nothing has been graded yet.</summary>
    public decimal? AveragePercentage { get; init; }
}

/// <summary>An assignment as a student sees it, including their own submission state.</summary>
public sealed class StudentAssignmentDto
{
    public Guid AssignmentId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public DateTime DueAt { get; init; }
    public decimal MaxMarks { get; init; }
    public bool AllowsLateSubmission { get; init; }
    public bool IsGraded { get; init; }
    public bool HasAttachment { get; init; }
    public string? AttachmentOriginalFileName { get; init; }

    public SubmissionStatus Status { get; init; } = SubmissionStatus.NotSubmitted;
    public DateTime? SubmittedAt { get; init; }
    public string? SubmittedFileName { get; init; }
    public decimal? MarksAwarded { get; init; }
    public decimal? Percentage { get; init; }
    public string? Feedback { get; init; }

    /// <summary>True when the deadline has passed, used to disable the upload control.</summary>
    public bool IsOverdue(DateTime now) => now > DueAt;

    /// <summary>
    /// Whether this student may still upload. A graded submission is final, and a closed
    /// assignment that forbids late work cannot accept anything.
    /// </summary>
    public bool CanSubmit(DateTime now)
    {
        if (Status == SubmissionStatus.Graded)
        {
            return false;
        }

        return !IsOverdue(now) || AllowsLateSubmission;
    }

    /// <summary>Human-readable deadline state, e.g. "3 days left" or "Late submissions closed".</summary>
    public string DueDescription(DateTime now)
    {
        if (IsOverdue(now))
        {
            return AllowsLateSubmission ? "Late submissions accepted" : "Late submissions closed";
        }

        var remaining = DueAt - now;

        if (remaining.TotalHours < 1)
        {
            return $"{(int)remaining.TotalMinutes} min left";
        }

        if (remaining.TotalDays < 1)
        {
            return $"{(int)remaining.TotalHours} h left";
        }

        return $"{(int)remaining.TotalDays} day(s) left";
    }
}

/// <summary>One row on a student's assignment list.</summary>
public sealed class StudentAssignmentListDto
{
    public IReadOnlyList<StudentAssignmentDto> Assignments { get; init; } = [];

    /// <summary>Work set but not yet handed in.</summary>
    public int PendingCount => Assignments.Count(a =>
        a.Status == SubmissionStatus.NotSubmitted);

    /// <summary>Handed in after the deadline.</summary>
    public int LateCount => Assignments.Count(a => a.Status == SubmissionStatus.Late);

    public int UngradedCount => Assignments.Count(a =>
        a.Status is SubmissionStatus.Submitted or SubmissionStatus.Late);

    /// <summary>Mean of graded percentages, or null when nothing has been graded yet.</summary>
    public decimal? AveragePercentage { get; init; }
}