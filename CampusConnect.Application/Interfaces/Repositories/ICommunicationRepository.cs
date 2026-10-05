namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Communication;
using CampusConnect.Domain.Enums;

/// <summary>Notification and notice queries.</summary>
public interface ICommunicationRepository
{
    /// <summary>A user's most recent notifications, newest first.</summary>
    Task<IReadOnlyList<NotificationDto>> GetRecentNotificationsAsync(
        Guid userId,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>Live notices addressed to the user's audience, newest first.</summary>
    Task<IReadOnlyList<NoticeDto>> GetActiveNoticesAsync(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        DateTime now,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>How many notifications the user has not read.</summary>
    Task<int> CountUnreadNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>How many live notices the user has not acknowledged.</summary>
    Task<int> CountUnreadNoticesAsync(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        DateTime now,
        CancellationToken cancellationToken = default);

    /// <summary>Marks one notification read. False when it was already read.</summary>
    Task<bool> MarkNotificationReadAsync(
        Guid notificationId,
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default);

    /// <summary>Marks every unread notification read for a user, returning how many changed.</summary>
    Task<int> MarkAllNotificationsReadAsync(
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default);

    /// <summary>Acknowledges a notice for a user. Idempotent.</summary>
    Task MarkNoticeReadAsync(
        Guid noticeId,
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default);

    /// <summary>Stores a notification for one user. Never fails on a duplicate.</summary>
    Task<Guid> AddNotificationAsync(
        NotificationWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>Stores a notification for every user holding a role.</summary>
    Task<int> AddNotificationForRoleAsync(
        string role,
        NotificationWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>Posts a broadcast notice.</summary>
    Task<Guid> AddNoticeAsync(NoticeWriteModel model, CancellationToken cancellationToken = default);

    /// <summary>Every notice ever posted, for the registrar's management list.</summary>
    Task<IReadOnlyList<NoticeDto>> GetAllNoticesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Soft-deletes a notice so it leaves every feed immediately.</summary>
    Task<bool> RemoveNoticeAsync(Guid noticeId, CancellationToken cancellationToken = default);
}

/// <summary>Entity-shaped payload for one notification.</summary>
public sealed class NotificationWriteModel
{
    public Guid? UserId { get; set; }
    public string Title { get; set; } = null!;
    public string Message { get; set; } = null!;
    public NotificationKind Kind { get; set; } = NotificationKind.General;
    public string? ActionUrl { get; set; }
}

/// <summary>Entity-shaped payload for a broadcast notice.</summary>
public sealed class NoticeWriteModel
{
    public string Title { get; set; } = null!;
    public string Body { get; set; } = null!;
    public NoticeAudience Audience { get; set; }
    public string? TargetRole { get; set; }
    public NoticeSeverity Severity { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? ActionUrl { get; set; }
    public Guid? PostedById { get; set; }
}