namespace CampusConnect.Application.Options;

/// <summary>
/// Registration policy limits. Bound from configuration so the registrar can change
/// them without a code change or redeploy.
/// </summary>
public sealed class RegistrationPolicyOptions
{
    public const string SectionName = "RegistrationPolicy";

    public decimal MinCredits { get; set; } = 9m;

    public decimal MaxCredits { get; set; } = 18m;

    /// <summary>CGPA below which a student must register below the maximum credit load.</summary>
    public decimal ProbationMaxCredits { get; set; } = 12m;

    public int MaxFailedAttempts { get; set; } = 3;
}