namespace CampusConnect.Application.Rules;

/// <summary>Rule identifiers, shared by the engine and its tests.</summary>
public static class RegistrationRuleCodes
{
    public const string OfferingNotOpen = "offering_not_open";
    public const string RegistrationClosed = "registration_closed";
    public const string AlreadyRegistered = "already_registered";
    public const string PrerequisiteMissing = "prerequisite_missing";
    public const string PrerequisiteGradeTooLow = "prerequisite_grade_too_low";
    public const string BelowMinimumCredits = "below_minimum_credits";
    public const string ExceedsMaximumCredits = "exceeds_maximum_credits";
    public const string IneligibleStatus = "ineligible_status";
    public const string SectionFull = "section_full";
    public const string NotInCurriculum = "not_in_curriculum";
}

/// <summary>A prerequisite the offering's course requires.</summary>
public sealed record PrerequisiteRequirement(
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    decimal MinimumGradePoint);

/// <summary>A prior attempt at a prerequisite, with the grade point earned.</summary>
public sealed record PrerequisiteAttempt(Guid CourseId, decimal GradePoint, bool Passed);

/// <summary>Everything the engine needs, gathered once by the service.</summary>
public sealed record RegistrationRequest(
    // Offering
    Guid OfferingId,
    string CourseCode,
    string CourseTitle,
    decimal CourseCredits,
    int CourseLevel,
    bool OfferingIsOpen,
    int SeatsRemaining,

    // Semester calendar
    bool IsRegistrationWindowOpen,
    bool IsDropWindowOpen,
    bool IsCurrentSemester,

    // Student
    Guid StudentId,
    Domain.Enums.StudentStatus StudentStatus,
    int SemesterNumber,

    // Credit accounting
    decimal CurrentRegisteredCredits,
    decimal MinimumCredits,
    decimal MaximumCredits,
    decimal ProbationMaximumCredits,

    // History
    bool AlreadyRegistered,
    IReadOnlyList<PrerequisiteRequirement> Prerequisites,
    IReadOnlyList<PrerequisiteAttempt> CompletedPrerequisites,

    // Curriculum
    bool IsCourseInStudentCurriculum,
    int CurriculumSemesterNumber);