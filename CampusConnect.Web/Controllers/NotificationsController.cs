namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Communication;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Communication;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// The notification bell, the full feed, and registrar notice management.
/// </summary>
/// <remarks>
/// Every action resolves the acting user from claims, never from a route or form value. A feed
/// that took a user id as a parameter would be a directory of everyone's private messages.
/// </remarks>
[Authorize]
public class NotificationsController : AppControllerBase
{
    private readonly INotificationService _notifications;
    private readonly INoticeService _notices;
    private readonly ICurrentUser _currentUser;

    public NotificationsController(
        INotificationService notifications,
        INoticeService notices,
        ICurrentUser currentUser)
    {
        _notifications = notifications;
        _notices = notices;
        _currentUser = currentUser;
    }

    /// <summary>Partial view for the bell dropdown, and the unread badge source.</summary>
    [HttpGet]
    public async Task<IActionResult> Feed(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var feed = await _notifications.GetFeedAsync(userId, cancellationToken);

        return PartialView("_Bell", feed);
    }

    /// <summary>Current unread total, used by the badge and by the SignalR client.</summary>
    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var feed = await _notifications.GetFeedAsync(userId, cancellationToken);

        return Json(new { count = feed.UnreadTotal });
    }

    /// <summary>The full feed: personal notifications and live notices.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Notifications";

        if (_currentUser.UserId is not { } userId)
        {
            return RedirectToAction("Index", "Home");
        }

        var feed = await _notifications.GetFullFeedAsync(userId, cancellationToken);

        return View(feed);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        await _notifications.MarkReadAsync(notificationId, userId, cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var marked = await _notifications.MarkAllReadAsync(userId, cancellationToken);

        // Notifications alone are not enough: the badge counts unread notices as well, so
        // clearing only the notification rows would leave the number unchanged and read as a
        // broken button.
        var feed = await _notifications.GetFullFeedAsync(userId, cancellationToken);

        // Sequential: every call shares the request's scoped DbContext.
        foreach (var notice in feed.Notices)
        {
            await _notices.MarkReadAsync(notice.Id, userId, cancellationToken);
        }

        var total = marked + feed.Notices.Count;

        TempData["StatusMessage"] = total == 0
            ? "You had no unread notifications."
            : $"{total} item(s) marked as read.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Acknowledges a single notice.
    /// <para>
    /// Without this the unread badge could never fall: the count included unread notices, but
    /// "Mark all read" only ever touched notifications, and the notices panel offered no button.
    /// A badge the user cannot clear is worse than no badge at all.
    /// </para>
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNoticeRead(Guid noticeId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        await _notices.MarkReadAsync(noticeId, userId, cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Acknowledges every notice currently visible to the user.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNoticesRead(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var feed = await _notifications.GetFullFeedAsync(userId, cancellationToken);

        // Sequential: every call shares the request's scoped DbContext.
        foreach (var notice in feed.Notices)
        {
            await _notices.MarkReadAsync(notice.Id, userId, cancellationToken);
        }

        TempData["StatusMessage"] = feed.Notices.Count == 0
            ? "You had no unread notices."
            : $"{feed.Notices.Count} notice(s) acknowledged.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Registrar notice management: list everything posted, withdraw, and post new.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.RegistrarOnly)]
    public async Task<IActionResult> Notices(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Notices";

        return View(await _notices.GetAllAsync(cancellationToken));
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.RegistrarOnly)]
    public IActionResult Compose()
    {
        ViewData["Title"] = "Post notice";

        return View(new NoticeFormDto
        {
            // Default to a week out: a notice that expires immediately is almost always a
            // mis-typed date rather than an intention.
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.RegistrarOnly)]
    public async Task<IActionResult> Compose(NoticeFormDto form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return View(form);
        }

        var result = await _notices.PublishAsync(form, _currentUser.UserId ?? Guid.Empty, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? "Notice published."
            : result.Error!.Message;

        return RedirectToAction(nameof(Notices));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.RegistrarOnly)]
    public async Task<IActionResult> Withdraw(Guid noticeId, CancellationToken cancellationToken)
    {
        var result = await _notices.WithdrawAsync(noticeId, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? "Notice withdrawn. It no longer appears in any feed."
            : result.Error!.Message;

        return RedirectToAction(nameof(Notices));
    }
}