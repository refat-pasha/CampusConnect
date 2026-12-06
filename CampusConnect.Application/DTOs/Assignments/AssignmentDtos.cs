namespace CampusConnect.Application.DTOs.Assignments;

using System.ComponentModel.DataAnnotations;

/// <summary>An assignment as a teacher sees it when managing the list.</summary>
public sealed class AssignmentDto
{
    public Guid Id { get; init; }
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public DateTime DueAt { get; init; }
    public decimal MaxMarks { get; init; }
    public bool AllowsLateSubmission { get; init; }
    public bool IsGraded { get; init; }
    public bool IsPublished { get; init; }
    public string? AttachmentOriginalFileName { get; init; }
    public bool HasAttachment { get; init; }

    public int SubmittedCount { get; init; }
    public int ExpectedCount { get; init; }

    /// <summary>True when the deadline has passed relative to the caller's clock.</summary>
    public bool IsOverdue(DateTime now) => now > DueAt;

    /// <summary>Countdown text for the teacher's list, e.g. "3 days left" or "Closed".</summary>
    public string DueDescription(DateTime now)
    {
        if (now > DueAt)
        {
            return "Closed";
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

/// <summary>Create or edit payload for an assignment.</summary>
public sealed class AssignmentFormDto
{
    /// <summary>
    /// Null when creating. The Edit link carries it as a route value, so the view must read
    /// it from the model rather than the query string.
    /// </summary>
    public Guid? Id { get; set; }

    [Required]
    public Guid OfferingId { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [Display(Name = "Title")]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = null!;

    [Display(Name = "Description")]
    [StringLength(2000)]
    public string? Description { get; set; }

    [Required]
    [Display(Name = "Due date and time")]
    public DateTime DueAt { get; set; }

    [Range(0.01, 1000, ErrorMessage = "Maximum marks must be greater than zero.")]
    [Display(Name = "Maximum marks")]
    public decimal MaxMarks { get; set; } = 10m;

    [Display(Name = "Allow late submissions")]
    public bool AllowsLateSubmission { get; set; } = true;

    [Display(Name = "Graded (contributes to marks)")]
    public bool IsGraded { get; set; } = true;

    [Display(Name = "Published")]
    public bool IsPublished { get; set; } = true;
}