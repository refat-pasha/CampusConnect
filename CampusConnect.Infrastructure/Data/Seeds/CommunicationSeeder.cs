namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Domain.Entities.Communication;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds a couple of live notices and personal notifications so the bell, the badge and the
/// feed all have something to show on a fresh clone.
/// </summary>
/// <remarks>
/// Idempotent: skipped once any notification exists, so real traffic is never overwritten.
/// <para>
/// One notice is deliberately seeded already expired. That is the only way to show the expiry
/// rule working on a first run — a live-only set of notices would leave an expired notice
/// looking like a bug the first time somebody filtered the feed.
/// </para>
/// </remarks>
public sealed class CommunicationSeeder(AppDbContext db, ILogger<CommunicationSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedNoticesAsync(cancellationToken);
        await SeedNotificationsAsync(cancellationToken);
    }

    private async Task SeedNoticesAsync(CancellationToken cancellationToken)
    {
        if (await db.Notices.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;

        db.Notices.AddRange(
            new Notice
            {
                Title = "Registration is open for the coming semester",
                Body = "Course registration is now open. Check your programme requirements and "
                     + "the add/drop window on the registration page before you finish.",
                Audience = NoticeAudience.Students,
                Severity = NoticeSeverity.Information,
                ActionUrl = "/Registration",
                ExpiresAt = now.AddDays(30)
            },
            new Notice
            {
                Title = "Library extended hours during revision",
                Body = "The library will open at 07:00 and close at 23:00 daily until the end of "
                     + "the examination period.",
                Audience = NoticeAudience.Everyone,
                Severity = NoticeSeverity.Information,
                ExpiresAt = now.AddDays(14)
            },
            new Notice
            {
                Title = "Staff briefing (expired)",
                Body = "This briefing has already passed and must not appear in any feed.",
                Audience = NoticeAudience.Staff,
                Severity = NoticeSeverity.Information,
                ExpiresAt = now.AddDays(-1)
            });

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded 3 notice(s), one of them already expired to demonstrate the expiry rule.");
    }

    private async Task SeedNotificationsAsync(CancellationToken cancellationToken)
    {
        if (await db.Notifications.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var studentUser = await db.Users
            .Where(u => u.StudentId != null)
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(cancellationToken);

        if (studentUser is null)
        {
            logger.LogWarning("Communication seeding skipped: no student account exists.");
            return;
        }

        var teacherUser = await db.Users
            .Where(u => u.TeacherId != null)
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(cancellationToken);

        db.Notifications.AddRange(
            new Notification
            {
                UserId = studentUser.Id,
                Title = "Welcome to CampusConnect",
                Message = "Your registration, attendance, results and fees are all in one place.",
                Kind = NotificationKind.General,
                ActionUrl = "/Home"
            },
            new Notification
            {
                UserId = studentUser.Id,
                Title = "Fee statement available",
                Message = "Your current fee sheet and payment history are ready to view.",
                Kind = NotificationKind.Fee,
                ActionUrl = "/Fees/MyFees"
            });

        if (teacherUser is not null)
        {
            db.Notifications.Add(new Notification
            {
                UserId = teacherUser.Id,
                Title = "Marks entry open",
                Message = "You have pending results waiting to be entered.",
                Kind = NotificationKind.ResultPublished,
                ActionUrl = "/Exams"
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded {Count} notification(s) for demo accounts.", await db.Notifications.CountAsync(cancellationToken));
    }
}