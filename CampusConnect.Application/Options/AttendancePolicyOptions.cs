namespace CampusConnect.Application.Options;

/// <summary>
/// Attendance policy thresholds, bound from configuration so the registrar can adjust them
/// per institution without a code change or redeploy.
/// </summary>
public sealed class AttendancePolicyOptions
{
    public const string SectionName = "AttendancePolicy";

    /// <summary>
    /// Minimum percentage required to be eligible to sit an exam. Falling below this is what
    /// produces the low-attendance warning on a student's dashboard.
    /// </summary>
    public decimal MinimumRequiredPercentage { get; set; } = 75m;

    /// <summary>
    /// Below this percentage a student is flagged critical. Expressed as a percentage rather
    /// than derived from the minimum so an institution can choose a different curve.
    /// </summary>
    public decimal CriticalPercentage { get; set; } = 60m;

    /// <summary>
    /// Number of consecutive absences after which a teacher is warned. Catches a student who
    /// stopped attending before their percentage visibly collapses.
    /// </summary>
    public int ConsecutiveAbsenceWarning { get; set; } = 3;

    public void Validate()
    {
        if (MinimumRequiredPercentage is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "AttendancePolicy MinimumRequiredPercentage must be between 0 and 100.");
        }

        if (CriticalPercentage is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "AttendancePolicy CriticalPercentage must be between 0 and 100.");
        }

        if (CriticalPercentage > MinimumRequiredPercentage)
        {
            throw new InvalidOperationException(
                "AttendancePolicy CriticalPercentage must be <= MinimumRequiredPercentage.");
        }

        if (ConsecutiveAbsenceWarning < 1)
        {
            throw new InvalidOperationException(
                "AttendancePolicy ConsecutiveAbsenceWarning must be at least 1.");
        }
    }
}