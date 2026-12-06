namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Rule identifiers for exams and results.</summary>
public static class ResultRuleCodes
{
    public const string ExamNotFound = "exam_not_found";
    public const string ResultNotFound = "result_not_found";
    public const string NotEnrolled = "not_enrolled";
    public const string IneligibleForExam = "ineligible_for_exam";
    public const string MarksExceedMaximum = "marks_exceed_maximum";
    public const string NegativeMarks = "negative_marks";
    public const string NoActiveGradeScale = "no_active_grade_scale";
    public const string NoGradeBandMatched = "no_grade_band_matched";
    public const string InvalidExamWindow = "invalid_exam_window";
    public const string RoomAlreadyInUse = "room_already_in_use";
    public const string InvigilatorAlreadyBusy = "invigilator_already_busy";
    public const string NotResultOwner = "not_result_owner";
}

/// <summary>
/// One band of the grading policy, as plain values. The engine never touches EF, so a scale
/// can be supplied from configuration, a seed, or a test.
/// </summary>
public sealed record GradeBandRule(
    string Letter,
    decimal MinPercentage,
    decimal MaxPercentage,
    decimal GradePoint,
    bool IsPass);

/// <summary>The outcome of grading one percentage against a scale.</summary>
public sealed record GradeOutcome(
    string Letter,
    decimal GradePoint,
    bool IsPass,
    decimal Percentage);

/// <summary>The components that make up a final mark.</summary>
public sealed record MarkComponents(
    decimal AttendanceMarks,
    decimal AssignmentMarks,
    decimal MidtermMarks,
    decimal FinalMarks,
    decimal AttendanceOutOf,
    decimal AssignmentOutOf,
    decimal MidtermOutOf,
    decimal FinalOutOf);

/// <summary>One course's contribution to a student's grade average.</summary>
public sealed record WeightedGrade(decimal Credits, decimal GradePoint);

/// <summary>An aggregated result across many courses.</summary>
public sealed record TranscriptSummary(
    decimal? SemesterGpa,
    decimal? CumulativeGpa,
    decimal AttemptedCredits,
    decimal EarnedCredits,
    int CoursesCounted);

public static class GradeCalculator
{
    /// <summary>
    /// Total percentage across every component. Returns 0 when nothing is out of, rather than
    /// dividing by zero — the caller separately refuses to grade a misconfigured scale.
    /// </summary>
    public static decimal Percentage(MarkComponents marks)
    {
        var outOf = marks.AttendanceOutOf + marks.AssignmentOutOf +
                    marks.MidtermOutOf + marks.FinalOutOf;

        if (outOf <= 0m)
        {
            return 0m;
        }

        var earned = Math.Max(0m,
            marks.AttendanceMarks + marks.AssignmentMarks + marks.MidtermMarks + marks.FinalMarks);

        // Capped at 100. The mark-entry grid rejects a component above its maximum, so the UI
        // path cannot exceed the total — but this method is public and also used by seeding and
        // any future import, and an unbounded result would happily produce 105%, which then
        // resolves to the top band and inflates a CGPA.
        var percentage = earned * 100m / outOf;

        return Math.Round(Math.Min(percentage, 100m), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Resolves a percentage against the grading scale.
    /// </summary>
    /// <remarks>
    /// Bands are evaluated highest-first with an inclusive lower bound, so a scale of
    /// 80-100, 75-80, 70-75 assigns 80% to the A band rather than the A- band. Rounding to two
    /// places before matching keeps the percentage shown to a student and the percentage used
    /// for grading identical.
    /// </remarks>
    public static GradeOutcome? Resolve(decimal percentage, IReadOnlyList<GradeBandRule> bands)
    {
        if (bands.Count == 0)
        {
            return null;
        }

        var rounded = Math.Round(percentage, 2, MidpointRounding.AwayFromZero);

        foreach (var band in bands.OrderByDescending(b => b.MinPercentage))
        {
            if (rounded >= band.MinPercentage && rounded < band.MaxPercentage)
            {
                return new GradeOutcome(band.Letter, band.GradePoint, band.IsPass, rounded);
            }
        }

        // Unmatched marks fall back by direction, not always to the top band.
        //
        // The original fallback existed so a scale whose top band excludes 100 (a data-entry
        // slip) would not fail a student who scored full marks. But it was applied to every
        // unmatched mark, including marks below the lowest band's floor — so on a scale whose
        // lowest band started at 40, a student scoring 0-39% was recorded with the *highest*
        // letter and grade point, and the fail could not be entered at all.
        var ordered = bands.OrderByDescending(b => b.MinPercentage).ToList();
        var top = ordered[0];

        if (rounded >= top.MinPercentage)
        {
            return new GradeOutcome(top.Letter, top.GradePoint, top.IsPass, rounded);
        }

        var bottom = ordered[^1];

        return new GradeOutcome(bottom.Letter, bottom.GradePoint, bottom.IsPass, rounded);
    }

    /// <summary>
    /// Weighted mean of grade points, weighted by course credits.
    /// </summary>
    /// <remarks>
    /// Returns null when there is nothing to average. "No results" and "an average of zero"
    /// are different facts, and a student with no published results must not be shown 0.00.
    /// </remarks>
    public static decimal? GradePointAverage(IEnumerable<WeightedGrade> grades)
    {
        var list = grades.ToList();

        if (list.Count == 0)
        {
            return null;
        }

        var totalCredits = list.Sum(g => g.Credits);

        // A set of courses that all carry zero credits means a misconfigured offering.
        // Treating it as empty is honest; dividing by zero is not.
        if (totalCredits <= 0m)
        {
            return null;
        }

        var weighted = list.Sum(g => g.Credits * g.GradePoint);

        return Math.Round(weighted / totalCredits, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Credits earned: the sum of credits for every course that passed. A failed course is an
    /// attempt and appears on the transcript, but earns nothing.
    /// </summary>
    public static decimal EarnedCredits(
        IReadOnlyList<WeightedGrade> grades,
        IReadOnlyList<bool> passed)
    {
        if (grades.Count != passed.Count)
        {
            throw new ArgumentException("Grades and pass flags must align.");
        }

        decimal earned = 0m;

        for (var i = 0; i < grades.Count; i++)
        {
            if (passed[i])
            {
                earned += grades[i].Credits;
            }
        }

        return earned;
    }
}