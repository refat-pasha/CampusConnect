namespace CampusConnect.Tests.Integration;

using CampusConnect.Application.Services.Communication;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

/// <summary>
/// Regression guard for the notification unread badge.
/// <para>
/// The badge counted unread <em>notices</em> as well as notifications, but nothing in the UI could
/// clear a notice: the notices panel had no button, and "Mark all read" only touched notification
/// rows. The badge therefore sat at a non-zero number forever, while the "For you" list beside it
/// read zero — a control that looks broken because it was. Exercised through the real services,
/// since the wiring between feed, count and acknowledgement is the thing that was wrong.
/// </para>
/// </summary>
public class NotificationUnreadBadgeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public NotificationUnreadBadgeTests(ApiFactory factory) => _factory = factory;

    private async Task<(Guid UserId, string Email)> SeedUserAsync(string email)
    {
        await _factory.SeedRolesAsync();

        using var scope = _factory.Services.CreateScope();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            IsActive = true,
            FullName = "Badge Tester",
            SecurityStamp = Guid.NewGuid().ToString()
        };

        var result = await users.CreateAsync(user, ApiFactory.TestPassword);
        result.Succeeded.Should().BeTrue(
            string.Join("; ", result.Errors.Select(e => e.Description)));

        return (user.Id, email);
    }

    private async Task<Guid> PublishNoticeAsync(string title)
    {
        using var scope = _factory.Services.CreateScope();

        var notices = scope.ServiceProvider.GetRequiredService<INoticeService>();

        var result = await notices.PublishAsync(
            new Application.DTOs.Communication.NoticeFormDto
            {
                Title = title,
                Body = $"Body for {title}",
                Audience = Domain.Enums.NoticeAudience.Everyone,
                Severity = Domain.Enums.NoticeSeverity.Information,
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            },
            Guid.NewGuid());

        result.IsSuccess.Should().BeTrue(result.Error?.Message);

        return result.Value;
    }

    /// <summary>
    /// The exact reported symptom: a notice is visible and counted as unread, but acknowledging it
    /// must remove it from both the feed and the count.
    /// </summary>
    [Fact]
    public async Task AcknowledgingANotice_ShouldRemoveItFromTheFeedAndTheUnreadCount()
    {
        var (userId, _) = await SeedUserAsync($"badge-{Guid.NewGuid():N}@campusconnect.test");
        var noticeId = await PublishNoticeAsync($"Badge notice {Guid.NewGuid():N}");

        using (var scope = _factory.Services.CreateScope())
        {
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var before = await notifications.GetFullFeedAsync(userId);

            before.Notices.Should().Contain(n => n.Id == noticeId);
            before.UnreadTotal.Should().BeGreaterThan(0);

            var notices = scope.ServiceProvider.GetRequiredService<INoticeService>();
            await notices.MarkReadAsync(noticeId, userId);

            var after = await notifications.GetFullFeedAsync(userId);

            after.Notices.Should().NotContain(n => n.Id == noticeId);
            after.UnreadTotal.Should().Be(0, "acknowledging the only notice must clear the badge");
        }
    }

    /// <summary>
    /// Acknowledging twice must be harmless. The unread count joins on the absence of a read row,
    /// so a duplicate would not change the answer but would bloat the table on every page view.
    /// </summary>
    [Fact]
    public async Task AcknowledgingTheSameNoticeTwice_ShouldBeIdempotent()
    {
        var (userId, _) = await SeedUserAsync($"badge2-{Guid.NewGuid():N}@campusconnect.test");
        var noticeId = await PublishNoticeAsync($"Idempotent notice {Guid.NewGuid():N}");

        using var scope = _factory.Services.CreateScope();

        var notices = scope.ServiceProvider.GetRequiredService<INoticeService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await notices.MarkReadAsync(noticeId, userId);
        await notices.MarkReadAsync(noticeId, userId);

        var reads = await db.NoticeReads
            .CountAsync(r => r.NoticeId == noticeId && r.UserId == userId);

        reads.Should().Be(1, "a second acknowledgement must not add another row");
    }
}