namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Communication;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Communication;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

/// <summary>Notification and notice queries.</summary>
public sealed class CommunicationRepository(AppDbContext db) : ICommunicationRepository
{
    public async Task<IReadOnlyList<NotificationDto>> GetRecentNotificationsAsync(
        Guid userId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Title = n.Title,
                Message = n.Message,
                Kind = n.Kind,
                ActionUrl = n.ActionUrl,
                CreatedAt = n.CreatedAt,
                IsRead = n.ReadAt != null
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Live notices addressed to the user, with expiry and acknowledgement filtered in SQL.
    /// </summary>
    /// <remarks>
    /// Expiry is checked here rather than by a cleanup job: a notice leaves every feed the
    /// moment it lapses, with nothing to run and no window where a stale notice is visible.
    /// The unread badge and the feed share this same predicate — a count derived from different
    /// rules than the list it labels is how a badge ends up lying.
    /// </remarks>
    private IQueryable<Notice> VisibleTo(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        DateTime now)
        => db.Notices
            .AsNoTracking()
            .Where(n => n.ExpiresAt == null || n.ExpiresAt > now)
            .Where(n => !db.NoticeReads.Any(r => r.NoticeId == n.Id && r.UserId == userId))
            .Where(n => n.Audience == NoticeAudience.Everyone ||
                        (n.Audience == NoticeAudience.Students && roleNames.Contains(AppRoles.Student)) ||
                        (n.Audience == NoticeAudience.Teachers && roleNames.Contains(AppRoles.Teacher)) ||
                        (n.Audience == NoticeAudience.Staff && IsStaff(roleNames)) ||
                        (n.Audience == NoticeAudience.SpecificRole && n.TargetRole != null &&
                         roleNames.Contains(n.TargetRole)));

    /// <summary>Translatable form of the staff role test.</summary>
    private static bool IsStaff(IReadOnlyCollection<string> roleNames)
        => roleNames.Contains(AppRoles.Admin) || roleNames.Contains(AppRoles.Registrar) ||
           roleNames.Contains(AppRoles.DepartmentAdmin) || roleNames.Contains(AppRoles.FinanceOfficer);

    public async Task<IReadOnlyList<NoticeDto>> GetActiveNoticesAsync(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        DateTime now,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await VisibleTo(userId, roleNames, now)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .Select(n => new NoticeDto
            {
                Id = n.Id,
                Title = n.Title,
                Body = n.Body,
                Audience = n.Audience,
                Severity = n.Severity,
                ActionUrl = n.ActionUrl,
                PublishedAt = n.CreatedAt,
                ExpiresAt = n.ExpiresAt,
                IsRead = false
            })
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountUnreadNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, cancellationToken);

    public Task<int> CountUnreadNoticesAsync(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        DateTime now,
        CancellationToken cancellationToken = default)
        => VisibleTo(userId, roleNames, now).CountAsync(cancellationToken);
    public async Task<bool> MarkNotificationReadAsync(
        Guid notificationId,
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default)
    {
        // The user id is part of the filter, not just a lookup: a crafted id must not be able
        // to mark another user's notification read.
        var updated = await db.Notifications
            .Where(n => n.Id == notificationId && n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, readAt), cancellationToken);

        return updated > 0;
    }

    public async Task<int> MarkAllNotificationsReadAsync(
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default)
    {
        return await db.Notifications
            .Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, readAt), cancellationToken);
    }

    public async Task MarkNoticeReadAsync(
        Guid noticeId,
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken = default)
    {
        // Idempotent by design: acknowledging twice must not add a second row, because the
        // unread count joins on the absence of one and a duplicate would not change the answer
        // but would bloat the table on every page view.
        var exists = await db.NoticeReads.AnyAsync(
            r => r.NoticeId == noticeId && r.UserId == userId, cancellationToken);

        if (exists)
        {
            return;
        }

        db.NoticeReads.Add(new NoticeRead { NoticeId = noticeId, UserId = userId, ReadAt = readAt });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> AddNotificationAsync(
        NotificationWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var notification = new Notification
        {
            UserId = model.UserId ?? throw new InvalidOperationException("A user is required."),
            Title = model.Title,
            Message = model.Message,
            Kind = model.Kind,
            ActionUrl = model.ActionUrl
        };

        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);

        return notification.Id;
    }

    public async Task<int> AddNotificationForRoleAsync(
        string role,
        NotificationWriteModel model,
        CancellationToken cancellationToken = default)
    {
        // A role with no members is not an error — a notice may be posted before the cohort
        // exists — so this simply adds nothing and returns zero.
        // The role membership is joined explicitly rather than through a navigation property:
        // ApplicationUser exposes no Roles collection, and adding one purely for this query
        // would widen the entity for a single caller.
        var userIds = await (
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
            join appRole in db.Roles.AsNoTracking() on userRole.RoleId equals appRole.Id
            where appRole.Name == role
            select user.Id)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (userIds.Count == 0)
        {
            return 0;
        }

        db.Notifications.AddRange(userIds.Select(userId => new Notification
        {
            UserId = userId,
            Title = model.Title,
            Message = model.Message,
            Kind = model.Kind,
            ActionUrl = model.ActionUrl
        }));

        await db.SaveChangesAsync(cancellationToken);

        return userIds.Count;
    }

    public async Task<Guid> AddNoticeAsync(
        NoticeWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var notice = new Notice
        {
            Title = model.Title,
            Body = model.Body,
            Audience = model.Audience,
            TargetRole = model.TargetRole,
            Severity = model.Severity,
            ExpiresAt = model.ExpiresAt,
            ActionUrl = model.ActionUrl,
            PostedById = model.PostedById
        };

        db.Notices.Add(notice);
        await db.SaveChangesAsync(cancellationToken);

        return notice.Id;
    }

    public async Task<IReadOnlyList<NoticeDto>> GetAllNoticesAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.Notices
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoticeDto
            {
                Id = n.Id,
                Title = n.Title,
                Body = n.Body,
                Audience = n.Audience,
                Severity = n.Severity,
                ActionUrl = n.ActionUrl,
                PublishedAt = n.CreatedAt,
                ExpiresAt = n.ExpiresAt,
                IsRead = false
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> RemoveNoticeAsync(
        Guid noticeId,
        CancellationToken cancellationToken = default)
    {
        // Soft delete, so the record of what was announced survives a withdrawal. The global
        // query filter drops it from every feed and from the unread count immediately.
        var updated = await db.Notices
            .Where(n => n.Id == noticeId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsDeleted, true), cancellationToken);

        return updated > 0;
    }
}