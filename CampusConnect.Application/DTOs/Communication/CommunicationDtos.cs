namespace CampusConnect.Application.DTOs.Communication;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>One broadcast notice in a feed.</summary>
public sealed class NoticeDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public NoticeAudience Audience { get; init; }
    public NoticeSeverity Severity { get; init; }
    public string? ActionUrl { get; init; }
    public DateTime PublishedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public bool IsRead { get; init; }
}

/// <summary>One notification in the bell dropdown.</summary>
public sealed class NotificationDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public NotificationKind Kind { get; init; }
    public string? ActionUrl { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool IsRead { get; init; }
}

/// <summary>
/// The bell's data: recent notifications plus the counts the badge needs.
/// </summary>
/// <remarks>
/// The unread counts come from separate count queries, not from counting the displayed rows.
/// The bell shows only the most recent handful, so counting those would report a badge of five
/// when a user has forty unread.
/// </remarks>
public sealed class NotificationFeedDto
{
    public IReadOnlyList<NotificationDto> Notifications { get; init; } = [];

    public int UnreadNotifications { get; init; }

    public int UnreadNotices { get; init; }

    /// <summary>Total driving the badge.</summary>
    public int UnreadTotal => UnreadNotifications + UnreadNotices;
}

/// <summary>The combined feed: personal notifications first, then broadcasts.</summary>
public sealed class CommunicationFeedDto
{
    public IReadOnlyList<NotificationDto> Notifications { get; init; } = [];

    public IReadOnlyList<NoticeDto> Notices { get; init; } = [];

    public int UnreadTotal { get; init; }
}

/// <summary>Form for posting a broadcast notice.</summary>
public sealed class NoticeFormDto
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = null!;

    [Required]
    [StringLength(4000)]
    public string Body { get; set; } = null!;

    public NoticeAudience Audience { get; set; } = NoticeAudience.Everyone;

    public string? TargetRole { get; set; }

    public NoticeSeverity Severity { get; set; } = NoticeSeverity.Information;

    /// <summary>Optional expiry. Null means the notice never expires.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Optional in-app link rendered as an anchor on the notice and the bell.
    /// <para>
    /// Must be a site-relative path. Without that restriction a <c>javascript:</c> value is a
    /// valid URL that Razor HTML-encodes but does not refuse, so a notice authored by a
    /// compromised registrar session would execute script in every reader's origin.
    /// </para>
    /// </summary>
    [StringLength(300)]
    [RegularExpression("^/(?![/\\\\]).*$",
        ErrorMessage = "Use an in-app path beginning with a single '/' (for example /Results).")]
    public string? ActionUrl { get; set; }
}