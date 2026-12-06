namespace CampusConnect.Domain.Entities.Communication;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// A broadcast notice from the registrar or administration, shown in every recipient's feed
/// until it expires.
/// </summary>
/// <remarks>
/// Soft-deletable but also <see cref="ExpiresAt"/>-aware: an expired notice is hidden rather
/// than deleted, so the record of what was announced survives. Filtering on expiry in the query
/// means the feed never has to be swept.
/// </remarks>
public class Notice : SoftDeletableEntity
{
    public string Title { get; set; } = null!;

    public string Body { get; set; } = null!;

    public NoticeAudience Audience { get; set; } = NoticeAudience.Everyone;

    /// <summary>Role name, used only when <see cref="Audience"/> is SpecificRole.</summary>
    public string? TargetRole { get; set; }

    public NoticeSeverity Severity { get; set; } = NoticeSeverity.Information;

    /// <summary>
    /// When the notice stops appearing in feeds. Null means it never expires. A notice is not
    /// hidden the moment it expires — anything already past its expiry date is dead news.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Optional link the notice points at, e.g. the results page.</summary>
    public string? ActionUrl { get; set; }

    /// <summary>Who posted it. Kept even if that account is later removed.</summary>
    public Guid? PostedById { get; set; }

    private readonly List<NoticeRead> _reads = [];

    public IReadOnlyList<NoticeRead> Reads => _reads;
}

/// <summary>
/// One user's acknowledgement of one notice.
/// </summary>
/// <remarks>
/// Read state is stored per user rather than as a flag on the notice, because a notice has
/// many readers and each one's read state is different. Without this row the unread badge
/// could only ever be all-or-nothing for the whole cohort.
/// </remarks>
public class NoticeRead : BaseEntity
{
    public Guid NoticeId { get; set; }

    public Guid UserId { get; set; }

    public DateTime ReadAt { get; set; }

    public Notice Notice { get; set; } = null!;
}

/// <summary>
/// A message addressed to one user, such as "your results have been published".
/// </summary>
/// <remarks>
/// Written to the database as well as pushed over SignalR. The push is best-effort — a user
/// with no open browser still needs to find out when they next sign in, and an unread badge
/// is the only thing that survives a closed tab.
/// </remarks>
public class Notification : SoftDeletableEntity
{
    public Guid UserId { get; set; }

    public string Title { get; set; } = null!;

    public string Message { get; set; } = null!;

    public NotificationKind Kind { get; set; } = NotificationKind.General;

    /// <summary>Where the notification links to, relative to the site root.</summary>
    public string? ActionUrl { get; set; }

    public DateTime? ReadAt { get; set; }

    public bool IsRead => ReadAt is not null;
}