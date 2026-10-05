namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>What the policy needs to decide about one set of component marks.</summary>
public sealed record MarkEntryRequest(
    Guid? ResultId,
    MarkComponents Marks,
    decimal AttendanceMaximum,
    decimal AssignmentMaximum,
    decimal MidtermMaximum,
    decimal FinalMaximum,
    ResultStatus CurrentStatus);

public sealed record MarkEntryDecision(bool IsValid, decimal Percentage, GradeOutcome? Grade, IReadOnlyList<Error> Violations);

/// <summary>
/// Validates component marks and resolves them against the active grade scale. Pure and
/// static: the scale and the maxima arrive as plain values.
/// </summary>
public static class MarkEntryPolicy
{
    /// <summary>
    /// Validates marks, then grades them.
    /// </summary>
    /// <remarks>
    /// Marks above a component maximum are rejected rather than clamped, because silently
    /// reducing 62 to 60 would hide a data-entry mistake from the teacher who made it.
    /// </remarks>
    public static MarkEntryDecision Evaluate(
        MarkEntryRequest request,
        IReadOnlyList<GradeBandRule> bands)
    {
        var violations = new List<Error>();

        // A published result is final. Re-opening it silently would let a teacher change a
        // grade the student has already seen and relied on.
        if (request.CurrentStatus == ResultStatus.Published ||
            request.CurrentStatus == ResultStatus.Failed)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.NotResultOwner,
                "This result has already been published and can no longer be edited."));

            return new MarkEntryDecision(false, 0m, null, violations);
        }

        CheckComponent(request.Marks.AttendanceMarks, request.AttendanceMaximum, "Attendance", violations);
        CheckComponent(request.Marks.AssignmentMarks, request.AssignmentMaximum, "Assignment", violations);
        CheckComponent(request.Marks.MidtermMarks, request.MidtermMaximum, "Midterm", violations);
        CheckComponent(request.Marks.FinalMarks, request.FinalMaximum, "Final", violations);

        if (bands.Count == 0)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.NoActiveGradeScale,
                "No active grading scale is configured. Ask the registrar to publish one."));

            return new MarkEntryDecision(false, 0m, null, violations);
        }

        var percentage = GradeCalculator.Percentage(request.Marks);
        var grade = GradeCalculator.Resolve(percentage, bands);

        if (grade is null)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.NoGradeBandMatched,
                "The grading scale has no bands, so this percentage cannot be graded."));

            return new MarkEntryDecision(false, percentage, null, violations);
        }

        return new MarkEntryDecision(violations.Count == 0, percentage, grade, violations);
    }

    /// <summary>Rejects negative marks and marks above the component maximum.</summary>
    private static void CheckComponent(
        decimal marks,
        decimal maximum,
        string label,
        List<Error> violations)
    {
        if (marks < 0m)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.NegativeMarks, $"{label} marks cannot be negative."));

            return;
        }

        if (marks > maximum)
        {
            violations.Add(Error.Validation(
                ResultRuleCodes.MarksExceedMaximum,
                $"{label} marks ({marks:0.##}) cannot exceed the maximum ({maximum:0.##})."));
        }
    }
}