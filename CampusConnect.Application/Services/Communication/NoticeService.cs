namespace CampusConnect.Application.Services.Communication;

using CampusConnect.Application.DTOs.Communication;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;

public interface INoticeService
{
    /// <summary>Posts a broadcast notice and tells recipients about it.</summary>
    Task<Result<Guid>> PublishAsync(
        NoticeFormDto form,
        Guid postedById,
        CancellationToken cancellationToken = default);

    /// <summary>Every notice posted so far, for the management list.</summary>
    Task<IReadOnlyList<NoticeDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Withdraws a notice. It leaves every feed immediately but the row is kept.</summary>
    Task<Result> WithdrawAsync(Guid noticeId, CancellationToken cancellationToken = default);

    /// <summary>Acknowledges a notice for the current user.</summary>
    Task MarkReadAsync(Guid noticeId, Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Broadcast notices: posted by the registrar, acknowledged per user.
/// </summary>
/// <remarks>
/// A notice is filtered by expiry at read time rather than by a cleanup job, so an expired
/// notice disappears from every feed the moment it lapses without anyone having to sweep it.
/// Withdrawing soft-deletes for the same reason: the row stays as a record, the feed does not.
/// </remarks>
public sealed class NoticeService(
    ICommunicationRepository repository,
    IRealtimeNotifier realtime,
    IDateTimeProvider clock,
    ILogger<NoticeService> logger) : INoticeService
{
    private DateTime Now => clock.UtcNow;

    public async Task<Result<Guid>> PublishAsync(
        NoticeFormDto form,
        Guid postedById,
        CancellationToken cancellationToken = default)
    {
        // An expiry in the past would publish a notice nobody can ever see, which reads as a
        // successful post that silently does nothing.
        if (form.ExpiresAt is { } expires && expires <= Now)
        {
            return Result<Guid>.Fail(Error.Validation(
                "notice_already_expired",
                "The expiry must be in the future, or left empty for a permanent notice."));
        }

        // A role-targeted notice with no role named would silently reach nobody.
        if (form.Audience == NoticeAudience.SpecificRole && string.IsNullOrWhiteSpace(form.TargetRole))
        {
            return Result<Guid>.Fail(Error.Validation(
                "notice_role_required",
                "Choose the role this notice is addressed to."));
        }

        var title = form.Title.Trim();
        var body = form.Body.Trim();

        var noticeId = await repository.AddNoticeAsync(
            new NoticeWriteModel
            {
                Title = title,
                Body = body,
                Audience = form.Audience,
                TargetRole = form.Audience == NoticeAudience.SpecificRole ? form.TargetRole!.Trim() : null,
                Severity = form.Severity,
                ExpiresAt = form.ExpiresAt,
                ActionUrl = form.ActionUrl,
                PostedById = postedById
            },
            cancellationToken);

        // Best-effort live nudge; a user who is not connected simply finds it in their feed.
        await realtime.NotifyRoleAsync(
            AudienceRole(form.Audience, form.TargetRole),
            title,
            Shorten(body),
            form.ActionUrl,
            cancellationToken);

        logger.LogInformation("Notice {NoticeId} published to {Audience}.", noticeId, form.Audience);

        return Result<Guid>.Success(noticeId);
    }

    public Task<IReadOnlyList<NoticeDto>> GetAllAsync(CancellationToken cancellationToken = default)
        => repository.GetAllNoticesAsync(cancellationToken);

    public async Task<Result> WithdrawAsync(Guid noticeId, CancellationToken cancellationToken = default)
    {
        var removed = await repository.RemoveNoticeAsync(noticeId, cancellationToken);

        return removed
            ? Result.Success()
            : Result.Failure("notice_not_found", "That notice was not found.");
    }

    public Task MarkReadAsync(Guid noticeId, Guid userId, CancellationToken cancellationToken = default)
        => repository.MarkNoticeReadAsync(noticeId, userId, Now, cancellationToken);

    /// <summary>A toast is a glance, not a reading. The full text stays in the feed.</summary>
    private static string Shorten(string body)
        => body.Length <= 140 ? body : string.Concat(body.AsSpan(0, 140), "…");

    /// <summary>
    /// Maps an audience to the role name used for the live push.
    /// </summary>
    /// <remarks>
    /// The role names are literal strings rather than <c>AppRoles</c> constants: that type lives
    /// in Infrastructure, and Application must not reference it. They are duplicated as string
    /// values here rather than pulled across layers, and <c>NoticeAudience</c> is what the
    /// repository filters on — the live push is a convenience, not the source of truth.
    /// </remarks>
    private static string AudienceRole(NoticeAudience audience, string? targetRole) => audience switch
    {
        NoticeAudience.Students => "Student",
        NoticeAudience.Teachers => "Teacher",
        NoticeAudience.Staff => "Registrar",
        NoticeAudience.SpecificRole => string.IsNullOrWhiteSpace(targetRole)
            ? "Student"
            : targetRole.Trim(),
        _ => string.Empty
    };
}