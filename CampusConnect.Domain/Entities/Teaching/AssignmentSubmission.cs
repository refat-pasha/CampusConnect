namespace CampusConnect.Domain.Entities.Teaching;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// One student's submission for one assignment. The stored file lives outside the database;
/// only the random file name is persisted.
/// </summary>
/// <remarks>
/// One row per (assignment, student): re-submitting before the deadline updates this row
/// rather than adding another, so a student correcting a file cannot silently accumulate
/// versions or break the unique index.
/// </remarks>
public class AssignmentSubmission : SoftDeletableEntity
{
    public Guid AssignmentId { get; set; }

    public Guid StudentId { get; set; }

    public string StoredFileName { get; set; } = null!;

    public string OriginalFileName { get; set; } = null!;

    public string ContentType { get; set; } = "application/octet-stream";

    public long SizeInBytes { get; set; }

    public DateTime SubmittedAt { get; set; }

    public SubmissionStatus Status { get; set; } = SubmissionStatus.NotSubmitted;

    /// <summary>Marks awarded. Null until graded; never assumed to be zero.</summary>
    public decimal? MarksAwarded { get; set; }

    public string? Feedback { get; set; }

    public DateTime? GradedAt { get; set; }

    public Guid? GradedBy { get; set; }

    // Navigation
    public Assignment Assignment { get; set; } = null!;

    public People.Student Student { get; set; } = null!;

    /// <summary>Percentage of the available marks, or null when ungraded.</summary>
    public decimal? Percentage =>
        MarksAwarded is null || Assignment.MaxMarks <= 0m
            ? null
            : Math.Round(MarksAwarded.Value * 100m / Assignment.MaxMarks, 2, MidpointRounding.AwayFromZero);
}