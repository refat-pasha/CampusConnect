namespace CampusConnect.Application.Services.Exams;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;

public interface IResultService
{
    /// <summary>The mark-entry grid for one offering.</summary>
    Task<ResultEntryDto?> GetEntryGridAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one student's component marks, graded against the active scale.</summary>
    Task<Result> SaveMarksAsync(
        Guid teacherId,
        ResultEntryFormDto form,
        CancellationToken cancellationToken = default);

    /// <summary>Publishes every pending result for an offering. Registrar-only.</summary>
    Task<Result<int>> PublishAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default);

    /// <summary>The registrar's publication queue: every section that has results.</summary>
    Task<IReadOnlyList<PublicationQueueRowDto>> GetPublicationQueueAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Publishes one section from the queue and notifies its students.</summary>
    Task<Result<int>> PublishSectionAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default);

    /// <summary>A student's transcript with per-semester and cumulative GPA.</summary>
    Task<TranscriptDto?> GetTranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Mark entry, publication and transcript use cases. Like every other service in Phases 4-8
/// this class holds no grading arithmetic: percentages, bands and averages all come from the
/// pure <see cref="GradeCalculator"/>.
/// </summary>
/// <remarks>
/// The split between <c>SaveMarksAsync</c> and <c>PublishAsync</c> is the separation of
/// duties the registrar role exists for: a teacher enters and revises marks, but only the
/// registrar publishes them, and only published results count toward a CGPA.
/// </remarks>
public sealed class ResultService(
    IExamRepository _repository,
    Services.Communication.INotificationService _notifications,
    ILogger<ResultService> _logger)
    : IResultService
{
    public async Task<ResultEntryDto?> GetEntryGridAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (!await _repository.IsTeacherOwnerOfOfferingAsync(teacherId, offeringId, cancellationToken))
        {
            return null;
        }

        return await _repository.GetResultGridAsync(offeringId, cancellationToken);
    }

    public async Task<Result> SaveMarksAsync(
        Guid teacherId,
        ResultEntryFormDto form,
        CancellationToken cancellationToken = default)
    {
        if (!await _repository.IsTeacherOwnerOfOfferingAsync(teacherId, form.OfferingId, cancellationToken))
        {
            _logger.LogWarning(
                "Teacher {TeacherId} tried to save marks for offering {OfferingId} they do not own.",
                teacherId, form.OfferingId);

            return Result.Failure(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        var grid = await _repository.GetResultGridAsync(form.OfferingId, cancellationToken);

        if (grid is null)
        {
            return Result.Failure(
                Error.NotFound("offering_not_found", "That course offering was not found."));
        }

        var scale = await _repository.GetActiveGradeScaleAsync(cancellationToken);

        if (scale is null)
        {
            return Result.Failure(Error.Validation(
                ResultRuleCodes.NoActiveGradeScale,
                "No active grading scale is configured. Ask the registrar to publish one."));
        }

        var bands = scale.Bands
            .Select(b => new GradeBandRule(
                b.Letter, b.MinPercentage, b.MaxPercentage, b.GradePoint, b.IsPass))
            .ToList();

        if (form.Entries.Count == 0)
        {
            return Result.Failure(Error.Validation(
                "no_marks_submitted", "There were no marks to save."));
        }

        // The whole grid is validated before anything is written. A partial save would leave
        // the section in a state the teacher never entered and cannot see.
        var rowById = grid.Rows.ToDictionary(r => r.ResultId);
        var writes = new List<ResultWriteModel>();

        foreach (var entry in form.Entries)
        {
            // A teacher may only mark a student who is actually registered for the section.
            if (!rowById.TryGetValue(entry.ResultId, out var row))
            {
                return Result.Failure(Error.Validation(
                    ResultRuleCodes.NotEnrolled,
                    "That student is not registered for this course section."));
            }

            var marks = new MarkComponents(
                entry.AttendanceMarks, entry.AssignmentMarks, entry.MidtermMarks, entry.FinalMarks,
                grid.AttendanceOutOf, grid.AssignmentOutOf, grid.MidtermOutOf, grid.FinalOutOf);

            var decision = MarkEntryPolicy.Evaluate(
                new MarkEntryRequest(entry.ResultId, marks, grid.AttendanceOutOf, grid.AssignmentOutOf,
                    grid.MidtermOutOf, grid.FinalOutOf, row.Status),
                bands);

            if (!decision.IsValid)
            {
                // Non-generic Result carries one Error, so every violation is joined rather than
                // silently dropping all but the first. The student is named because the grid is
                // saved as a batch and a bare violation would not say which row to fix.
                var detail = string.Join(" ", decision.Violations.Select(v => v.Message));

                return Result.Failure(Error.Validation(
                    decision.Violations[0].Code,
                    $"{row.StudentName} ({row.StudentNumber}): {detail}"));
            }

            writes.Add(new ResultWriteModel
            {
                Id = entry.ResultId,
                OfferingId = form.OfferingId,
                StudentId = row.StudentId,
                AttendanceMarks = entry.AttendanceMarks,
                AssignmentMarks = entry.AssignmentMarks,
                MidtermMarks = entry.MidtermMarks,
                FinalMarks = entry.FinalMarks,
                AttendanceOutOf = grid.AttendanceOutOf,
                AssignmentOutOf = grid.AssignmentOutOf,
                MidtermOutOf = grid.MidtermOutOf,
                FinalOutOf = grid.FinalOutOf,
                TotalPercentage = decision.Percentage,
                LetterGrade = decision.Grade!.Letter,
                GradePoint = decision.Grade.GradePoint,
                GradeScaleId = scale.Id,

                // Saving a mark never publishes. Publication is a separate, registrar-only act.
                Status = ResultStatus.Pending,
                Remarks = string.IsNullOrWhiteSpace(entry.Remarks) ? null : entry.Remarks.Trim()
            });
        }

        await _repository.SaveResultsAsync(writes, cancellationToken);

        _logger.LogInformation(
            "Marks saved by teacher {TeacherId} for {Count} student(s) in offering {OfferingId}.",
            teacherId, writes.Count, form.OfferingId);

        return Result.Success();
    }

    public Task<IReadOnlyList<PublicationQueueRowDto>> GetPublicationQueueAsync(
        CancellationToken cancellationToken = default)
        => _repository.GetPublicationQueueAsync(cancellationToken);

    /// <summary>
    /// Publishes one section for the registrar and notifies its students.
    /// </summary>
    /// <remarks>
    /// The same path as the teacher-facing <see cref="PublishAsync"/>, so both entry points
    /// release results identically and notify identically. A registrar publishing from their
    /// own queue and a registrar using the teacher's grid must not diverge in behaviour.
    /// </remarks>
    public Task<Result<int>> PublishSectionAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default)
        => PublishAsync(offeringId, publisherId, cancellationToken);

    public async Task<Result<int>> PublishAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default)
    {
        var grid = await _repository.GetResultGridAsync(offeringId, cancellationToken);

        if (grid is null)
        {
            return Result<int>.Fail(
                Error.NotFound("offering_not_found", "That course offering was not found."));
        }

        if (grid.PendingCount == 0)
        {
            return Result<int>.Fail(Error.Validation(
                "nothing_to_publish", "There are no unpublished results for this section."));
        }

        var published = await _repository.PublishResultsAsync(offeringId, publisherId, cancellationToken);

        await NotifyStudentsAsync(grid, published, cancellationToken);

        _logger.LogInformation(
            "Results published by {PublisherId} for offering {OfferingId}: {Count} result(s).",
            publisherId, offeringId, published);

        return Result<int>.Success(published);
    }

    /// <summary>
    /// Tells every affected student that their results are out.
    /// </summary>
    /// <remarks>
    /// Best-effort by design: a student with no linked login is skipped, and a failure here is
    /// logged rather than thrown. The results are already published and committed at this point,
    /// so failing the whole request would tell the registrar their action failed when it did not.
    /// The student can still find the results on their transcript without any notification.
    /// </remarks>
    private async Task NotifyStudentsAsync(
        ResultEntryDto grid,
        int publishedCount,
        CancellationToken cancellationToken)
    {
        try
        {
            // Every row in the grid is a student of the section that was just released, so all
            // of them are notified. Filtering on Published/Failed here would match nothing:
            // the grid is fetched *before* the publish runs, so at this point every row still
            // reads Pending.
            var studentIds = grid.Rows
                .Select(r => r.StudentId)
                .Distinct()
                .ToList();

            if (studentIds.Count == 0)
            {
                return;
            }

            var userIds = await _repository.GetUserIdsForStudentsAsync(studentIds, cancellationToken);

            foreach (var userId in userIds.Values)
            {
                await _notifications.NotifyAsync(
                    userId,
                    "Results published",
                    $"{publishedCount} result(s) for {grid.CourseCode} ({grid.SectionCode}) " +
                    "have been released.",
                    NotificationKind.ResultPublished,
                    "/Results",
                    cancellationToken);
            }

            _logger.LogInformation(
                "Notified {Notified} of {Students} student(s) of published results for {CourseCode}.",
                userIds.Count, studentIds.Count, grid.CourseCode);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex, "Results were published but the student notification failed.");
        }
    }

    public async Task<TranscriptDto?> GetTranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
        => await _repository.GetTranscriptAsync(studentId, cancellationToken);
}