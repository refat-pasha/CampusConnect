namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// Raw counts for one student's attendance in one course offering.
/// </summary>
/// <remarks>
/// Counts rather than a precomputed percentage: the same rows back the percentage, the
/// standing and the warning text, so deriving all three from one place keeps them consistent.
/// </remarks>
public sealed record AttendanceCounts(int Held, int Attended, int Absent, int Late, int Excused);

/// <summary>Result of evaluating one student's attendance.</summary>
public sealed record AttendanceSummary(
    int Held,
    int Attended,
    int Absent,
    int Late,
    int Excused,
    int CountedSessions,
    decimal Percentage,
    AttendanceStanding Standing,
    string Message);

/// <summary>
/// Computes attendance percentages and standing. Pure and static, matching
/// <c>ScheduleConflictDetector</c> and <c>RegistrationRuleEngine</c>: no database, no clock.
/// </summary>
public static class AttendanceCalculator
{
    /// <summary>
    /// Percentage of countable sessions the student attended.
    /// <para>
    /// Excused absences are excluded from the denominator, and a student with no countable
    /// sessions reports 100% with an <see cref="AttendanceStanding.Undetermined"/> standing
    /// rather than a misleading 0% — "no data yet" and "never attended" are different facts,
    /// and conflating them would put a brand-new student straight into a warning state.
    /// </para>
    /// </summary>
    public static decimal Percentage(AttendanceCounts counts)
    {
        var countable = CountableSessions(counts);

        if (countable == 0)
        {
            return 100m;
        }

        // Late is added here rather than relying on the caller to pre-sum it. Attended and
        // Late arrive as separate fields, and a caller that passes only the Present count
        // would otherwise silently drop late arrivals out of every percentage.
        var attended = counts.Attended + counts.Late;

        // Rounded to two places so the displayed value is exactly the stored value. Left
        // unrounded, a repeating decimal would render as 87.4999% in some locales and 87.5%
        // in others, which looks like a bug to the user.
        return Math.Round(attended * 100m / countable, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Classifies the percentage against the configured warning and minimum thresholds.
    /// </summary>
    public static AttendanceStanding Standing(decimal percentage, int countableSessions, decimal minRequired)
    {
        // No sessions means no standing. Returning Critical here would flag every student in
        // the first week of a course, before a single class has been held.
        if (countableSessions == 0)
        {
            return AttendanceStanding.Undetermined;
        }

        return percentage switch
        {
            // A student sitting exactly on the minimum requirement is compliant, not at risk.
            _ when percentage >= minRequired => AttendanceStanding.Safe,
            _ when percentage >= minRequired * 0.8m => AttendanceStanding.AtRisk,
            _ => AttendanceStanding.Critical
        };
    }

    /// <summary>Evaluates counts into a full summary in one call.</summary>
    public static AttendanceSummary Evaluate(AttendanceCounts counts, decimal minRequired)
    {
        var countable = CountableSessions(counts);
        var percentage = Percentage(counts);
        var standing = Standing(percentage, countable, minRequired);

        return new AttendanceSummary(
            counts.Held,
            counts.Attended,
            counts.Absent,
            counts.Late,
            counts.Excused,
            countable,
            percentage,
            standing,
            Message(standing, percentage, countable));
    }

    /// <summary>
    /// Sessions that count in the denominator. Every status except <c>Excused</c> counts:
    /// an unrecorded session is a real absence until a teacher says otherwise.
    /// </summary>
    public static int CountableSessions(AttendanceCounts counts) => counts.Held - counts.Excused;

    /// <summary>Human-readable standing, shown next to the percentage.</summary>
    private static string Message(AttendanceStanding standing, decimal percentage, int countable)
    {
        if (standing == AttendanceStanding.Undetermined)
        {
            return countable == 0
                ? "No classes held yet."
                : "No countable sessions recorded yet.";
        }

        return standing switch
        {
            AttendanceStanding.Safe => $"Attendance {percentage:0.##}% — above the required minimum.",
            AttendanceStanding.AtRisk =>
                $"Attendance {percentage:0.##}% — below the required minimum. Attend more classes to recover.",
            _ =>
                $"Attendance {percentage:0.##}% — critically low. The student may not be eligible to sit the exam."
        };
    }
}