namespace CampusConnect.Domain.Entities.Teaching;

using CampusConnect.Domain.Common;

/// <summary>
/// A piece of work set by a teacher for one course offering, with a deadline and a mark scale.
/// </summary>
public class Assignment : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>When the work is due. Compared against the submission time, not the date.</summary>
    public DateTime DueAt { get; set; }

    /// <summary>Maximum marks available, used to derive a percentage when grading.</summary>
    public decimal MaxMarks { get; set; } = 10m;

    /// <summary>
    /// Whether a submission after <see cref="DueAt"/> is accepted. When false the service
    /// refuses the upload outright rather than recording a late submission.
    /// </summary>
    public bool AllowsLateSubmission { get; set; } = true;

    /// <summary>Attachment supplied with the brief, stored outside the database.</summary>
    public string? AttachmentStoredFileName { get; set; }

    public string? AttachmentOriginalFileName { get; set; }

    /// <summary>Excluded from grading and counting, e.g. a diagnostic worth no marks.</summary>
    public bool IsGraded { get; set; } = true;

    public bool IsPublished { get; set; } = true;

    public DateTime? PublishedAt { get; set; }

    // Navigation
    public Academics.CourseOffering Offering { get; set; } = null!;

    public ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();

    /// <summary>
    /// Whether the deadline has passed at the supplied moment. Centralised so a late
    /// submission cannot be judged by one screen and honoured by another.
    /// </summary>
    public bool IsOverdue(DateTime now) => now > DueAt;
}