namespace CampusConnect.Application.Services.Communication;

using CampusConnect.Application.DTOs.Communication;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;

public interface INotificationService
{
    /// <summary>The bell's dropdown: recent notifications plus true unread counts.</summary>
    Task<NotificationFeedDto> GetFeedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Everything for the full notifications page.</summary>
    Task<CommunicationFeedDto> GetFullFeedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Marks one notification read, then returns the refreshed unread count.</summary>
    Task<int> MarkReadAsync(Guid notificationId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Marks everything read, returning how many were newly marked.</summary>
    Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Records a notification and pushes it live to the user.</summary>
    Task NotifyAsync(
        Guid userId,
        string title,
        string message,
        NotificationKind kind = NotificationKind.General,
        string? actionUrl = null,
        CancellationToken cancellationToken = default);

    /// <summary>Records a notification for every user in a role and pushes it live.</summary>
    Task<int> NotifyRoleAsync(
        string role,
        string title,
        string message,
        NotificationKind kind = NotificationKind.General,
        string? actionUrl = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Personal notifications: stored always, pushed when the user happens to be connected.
/// </summary>
/// <remarks>
/// Every notification is written to the database before it is pushed. The push is a
/// best-effort convenience for a user with a tab open; the durable record is the database row,
/// and a lost push means only that the bell did not light up in the moment. Writing in the
/// other order would risk a toast for a notification that was never stored.
/// </remarks>
public sealed class NotificationService(
    ICommunicationRepository repository,
    IRealtimeNotifier realtime,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    ILogger<NotificationService> logger) : INotificationService
{
    private DateTime Now => clock.UtcNow;

    public async Task<NotificationFeedDto> GetFeedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var roles = currentUser.Roles;
        var now = Now;

        // Sequential, not Task.WhenAll. EF Core forbids concurrent operations on a single
        // DbContext, and every query here shares the request's scoped instance — running them
        // in parallel throws "a second operation was started on this context instance" and
        // fails the whole page with a 500.
        var notifications = await repository.GetRecentNotificationsAsync(userId, 8, cancellationToken);
        var unreadNotifications = await repository.CountUnreadNotificationsAsync(userId, cancellationToken);
        var unreadNotices = await repository.CountUnreadNoticesAsync(userId, roles, now, cancellationToken);

        return new NotificationFeedDto
        {
            Notifications = notifications,
            UnreadNotifications = unreadNotifications,
            UnreadNotices = unreadNotices
        };
    }

    public async Task<CommunicationFeedDto> GetFullFeedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var roles = currentUser.Roles;
        var now = Now;

        // Sequential for the same reason as GetFeedAsync.
        var notifications = await repository.GetRecentNotificationsAsync(userId, 50, cancellationToken);
        var notices = await repository.GetActiveNoticesAsync(userId, roles, now, 50, cancellationToken);
        var unreadNotifications = await repository.CountUnreadNotificationsAsync(userId, cancellationToken);
        var unreadNotices = await repository.CountUnreadNoticesAsync(userId, roles, now, cancellationToken);

        return new CommunicationFeedDto
        {
            Notifications = notifications,
            Notices = notices,
            UnreadTotal = unreadNotifications + unreadNotices
        };
    }
    public async Task<int> MarkReadAsync(
        Guid notificationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // The user id is passed to the update as well, so a crafted id cannot mark somebody
        // else's notification read.
        await repository.MarkNotificationReadAsync(notificationId, userId, Now, cancellationToken);

        return await repository.CountUnreadNotificationsAsync(userId, cancellationToken);
    }

    public async Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var marked = await repository.MarkAllNotificationsReadAsync(userId, Now, cancellationToken);

        logger.LogInformation("User {UserId} marked {Count} notification(s) read.", userId, marked);

        return marked;
    }

    public async Task NotifyAsync(
        Guid userId,
        string title,
        string message,
        NotificationKind kind = NotificationKind.General,
        string? actionUrl = null,
        CancellationToken cancellationToken = default)
    {
        await repository.AddNotificationAsync(
            new NotificationWriteModel
            {
                UserId = userId,
                Title = title,
                Message = message,
                Kind = kind,
                ActionUrl = actionUrl
            },
            cancellationToken);

        await realtime.NotifyUserAsync(userId, title, message, actionUrl, cancellationToken);
    }

    public async Task<int> NotifyRoleAsync(
        string role,
        string title,
        string message,
        NotificationKind kind = NotificationKind.General,
        string? actionUrl = null,
        CancellationToken cancellationToken = default)
    {
        var count = await repository.AddNotificationForRoleAsync(
            role,
            new NotificationWriteModel
            {
                Title = title,
                Message = message,
                Kind = kind,
                ActionUrl = actionUrl
            },
            cancellationToken);

        await realtime.NotifyRoleAsync(role, title, message, actionUrl, cancellationToken);

        return count;
    }
}