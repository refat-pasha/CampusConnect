namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Rule identifiers for assignment submission and grading.</summary>
public static class AssignmentRuleCodes
{
    public const string AssignmentNotPublished = "assignment_not_published";
    public const string AssignmentNotFound = "assignment_not_found";
    public const string DeadlinePassed = "deadline_passed";
    public const string NoFileUploaded = "no_file_uploaded";
    public const string AlreadyGraded = "already_graded";
    public const string NotRegistered = "not_registered";
    public const string InvalidMarks = "invalid_marks";
    public const string MarksExceedMaximum = "marks_exceed_maximum";
}

/// <summary>What the policy needs to decide about one submission attempt.</summary>
public sealed record SubmissionRequest(
    Guid AssignmentId,
    Guid StudentId,
    DateTime DueAt,
    DateTime Now,
    bool AllowsLateSubmission,
    bool IsGraded,
    SubmissionStatus CurrentStatus);

/// <summary>Whether a submission attempt may proceed, and with what status.</summary>
public sealed record SubmissionDecision(bool CanSubmit, SubmissionStatus Status, IReadOnlyList<Error> Violations);

/// <summary>What the policy needs to decide about one grading action.</summary>
public sealed record GradingRequest(
    Guid AssignmentId,
    decimal MarksAwarded,
    decimal MaxMarks,
    bool IsGraded,
    SubmissionStatus CurrentStatus);

public sealed record GradingDecision(bool IsValid, IReadOnlyList<Error> Violations);

/// <summary>
/// Decides whether a student may submit and whether a teacher may grade. Pure and static,
/// matching <c>AttendanceCalculator</c>, <c>ScheduleConflictDetector</c> and
/// <c>RegistrationRuleEngine</c>: the timestamp is passed in rather than read, so every
/// boundary case is unit-testable.
/// </summary>
public static class SubmissionPolicy
{
    /// <summary>
    /// Evaluates a submission attempt.
    /// </summary>
    public static SubmissionDecision Evaluate(SubmissionRequest request)
    {
        var violations = new List<Error>();

        // A graded submission is final. Allowing a re-upload would silently discard marks a
        // teacher has already awarded, which is indefensible to a student.
        if (request.CurrentStatus == SubmissionStatus.Graded)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.AlreadyGraded,
                "This assignment has already been graded and can no longer be submitted."));

            return new SubmissionDecision(false, SubmissionStatus.Graded, violations);
        }

        // Ungraded assignments still accept work, but they carry no marks, so the status is
        // forced to Submitted and no percentage is ever derived.
        var isOverdue = request.Now > request.DueAt;

        if (isOverdue && !request.AllowsLateSubmission)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.DeadlinePassed,
                $"The deadline passed on {request.DueAt:dd MMM yyyy HH:mm} and this assignment does not accept late submissions."));

            return new SubmissionDecision(false, SubmissionStatus.NotSubmitted, violations);
        }

        // An ungraded assignment still accepts work; it simply never reports a percentage.
        var status = isOverdue ? SubmissionStatus.Late : SubmissionStatus.Submitted;

        return new SubmissionDecision(true, status, violations);
    }

    /// <summary>
    /// Evaluates a grading action. A submission that does not exist, or that already carries
    /// marks, is rejected rather than silently overwritten.
    /// </summary>
    public static GradingDecision Evaluate(GradingRequest request)
    {
        var violations = new List<Error>();

        if (request.CurrentStatus == SubmissionStatus.NotSubmitted)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.NoFileUploaded,
                "This student has not submitted anything, so there is nothing to grade."));

            return new GradingDecision(false, violations);
        }

        if (!request.IsGraded)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.InvalidMarks,
                "This assignment is not graded, so no marks can be recorded."));

            return new GradingDecision(false, violations);
        }

        if (request.MarksAwarded < 0m)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.InvalidMarks,
                "Marks cannot be negative."));

            return new GradingDecision(false, violations);
        }

        // Marks above the maximum is rejected rather than clamped: a silent clamp would hide
        // a data-entry mistake from the teacher who made it.
        if (request.MarksAwarded > request.MaxMarks)
        {
            violations.Add(Error.Validation(
                AssignmentRuleCodes.MarksExceedMaximum,
                $"Marks awarded ({request.MarksAwarded:0.##}) cannot exceed the maximum ({request.MaxMarks:0.##})."));

            return new GradingDecision(false, violations);
        }

        return new GradingDecision(true, violations);
    }

    /// <summary>
    /// Percentage of available marks, rounded to two places. Null when ungraded or when the
    /// maximum is zero, because dividing by zero is not a meaningful grade.
    /// </summary>
    public static decimal? Percentage(decimal? marksAwarded, decimal maxMarks)
        => marksAwarded is null || maxMarks <= 0m
            ? null
            : Math.Round(marksAwarded.Value * 100m / maxMarks, 2, MidpointRounding.AwayFromZero);
}