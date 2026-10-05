namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>One exam already occupying a room or an invigilator.</summary>
public sealed record ExistingExamSlot(
    Guid ExamId,
    string Title,
    DateTime StartsAt,
    DateTime EndsAt,
    Guid? ClassroomId,
    Guid? InvigilatorId);

/// <summary>What the policy needs to decide about one exam scheduling attempt.</summary>
public sealed record ExamScheduleRequest(
    Guid? ExcludingExamId,
    DateTime StartsAt,
    DateTime EndsAt,
    Guid? ClassroomId,
    Guid? InvigilatorId,
    IReadOnlyList<ExistingExamSlot> ExistingExams);

public sealed record ExamScheduleDecision(bool CanSchedule, IReadOnlyList<Error> Violations);

/// <summary>
/// Decides whether an exam may be scheduled. Pure and static, matching the other Phase 4-8
/// engines: the timestamps arrive as values so the overlap boundary is unit-testable.
/// </summary>
public static class ExamConflictDetector
{
    /// <summary>
    /// Half-open overlap test: [aStart, aEnd) against [bStart, bEnd), matching
    /// <c>ScheduleConflictDetector</c>. Two exams back to back in one room do not clash.
    /// </summary>
    internal static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
        => aStart < bEnd && bStart < aEnd;

    /// <summary>Evaluates an exam for time-window validity, room clashes and invigilator clashes.</summary>
    public static ExamScheduleDecision Evaluate(ExamScheduleRequest request)
    {
        var violations = new List<Error>();

        if (request.EndsAt <= request.StartsAt)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.InvalidExamWindow,
                "The exam must end after it starts."));

            return new ExamScheduleDecision(false, violations);
        }

        foreach (var existing in request.ExistingExams)
        {
            if (request.ExcludingExamId is { } id && existing.ExamId == id)
            {
                continue;
            }

            if (!Overlaps(request.StartsAt, request.EndsAt, existing.StartsAt, existing.EndsAt))
            {
                continue;
            }

            if (request.ClassroomId is { } room && existing.ClassroomId == room)
            {
                violations.Add(Error.Conflict(
                    ResultRuleCodes.RoomAlreadyInUse,
                    $"That room is already booked for \"{existing.Title}\" " +
                    $"({existing.StartsAt:dd MMM HH:mm}–{existing.EndsAt:HH:mm})."));
            }

            if (request.InvigilatorId is { } invigilator && existing.InvigilatorId == invigilator)
            {
                violations.Add(Error.Conflict(
                    ResultRuleCodes.InvigilatorAlreadyBusy,
                    $"That invigilator is already supervising \"{existing.Title}\" " +
                    $"({existing.StartsAt:dd MMM HH:mm}–{existing.EndsAt:HH:mm})."));
            }
        }

        // Every violation is reported, not just the first, so a scheduler fixes the whole
        // clash list in one pass.
        return new ExamScheduleDecision(violations.Count == 0, violations);
    }
}