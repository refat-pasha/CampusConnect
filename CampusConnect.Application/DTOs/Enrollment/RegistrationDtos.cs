using CampusConnect.Application.Interfaces.Repositories;

namespace CampusConnect.Application.DTOs.Enrollment;

/// <summary>
/// Flat projections of the data the registration service needs. Declared here rather
/// than in Infrastructure so the Application layer never references EF Core.
/// </summary>
public sealed record OfferingSnapshot(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string Title,
    decimal CreditHours,
    int Level,
    string SectionCode,
    string TeacherName,
    int SeatsRemaining,
    string DeliveryMode,
    bool IsOpenForRegistration);

public sealed record PrerequisiteSnapshot(
    Guid CourseId,
    Guid PrerequisiteCourseId,
    string PrerequisiteCode,
    string PrerequisiteTitle,
    decimal MinimumGradePoint);

public sealed record PrerequisiteAttemptSnapshot(Guid CourseId, decimal GradePoint, bool Passed);

public sealed record CurriculumSnapshot(Guid CourseId, int SemesterNumber);

public sealed record StudentRegistrationSnapshot(
    Guid Id,
    Guid OfferingId,
    string CourseCode,
    string Title,
    decimal CreditHours,
    string SectionCode,
    string TeacherName,
    string Status,
    DateTime RegisteredAt,
    DateTime? DroppedAt);

/// <summary>A course offering shown on the registration screen, with eligibility previews.</summary>
public sealed class OfferableCourseDto
{
    public Guid OfferingId { get; init; }

    public Guid CourseId { get; init; }

    public string CourseCode { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public decimal CreditHours { get; init; }

    public int Level { get; init; }

    public string SectionCode { get; init; } = string.Empty;

    public string TeacherName { get; init; } = string.Empty;

    public int SeatsRemaining { get; init; }

    public string DeliveryMode { get; init; } = string.Empty;

    /// <summary>Prerequisite codes this student still needs, for the UI to show up front.</summary>
    public IReadOnlyList<string> MissingPrerequisites { get; init; } = [];

    public bool InCurriculum { get; init; }

    public int CurriculumSemesterNumber { get; init; }

    /// <summary>Result of running the rule engine, so the UI can explain every block.</summary>
    public RegistrationCheckResultDto Eligibility { get; init; } = new();
}

/// <summary>The engine's verdict plus advisories.</summary>
public sealed class RegistrationCheckResultDto
{
    public bool CanRegister { get; init; }

    public IReadOnlyList<RuleMessageDto> Violations { get; init; } = [];

    public IReadOnlyList<RuleMessageDto> Warnings { get; init; } = [];

    public decimal ProjectedCredits { get; init; }
}

public sealed record RuleMessageDto(string Code, string Message);

/// <summary>One row in a student's current registration list.</summary>
public sealed class StudentRegistrationDto
{
    public Guid RegistrationId { get; init; }

    public Guid OfferingId { get; init; }

    public string CourseCode { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public decimal CreditHours { get; init; }

    public string SectionCode { get; init; } = string.Empty;

    public string TeacherName { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public DateTime RegisteredAt { get; init; }

    public DateTime? DroppedAt { get; init; }
}

/// <summary>Everything the registration page needs in one round trip.</summary>
public sealed class RegistrationPageDto
{
    public Guid StudentId { get; init; }

    public string StudentName { get; init; } = string.Empty;

    public string StudentNumber { get; init; } = string.Empty;

    public Guid SemesterId { get; init; }

    public string SemesterName { get; init; } = string.Empty;

    public bool IsRegistrationOpen { get; init; }

    public bool IsDropWindowOpen { get; init; }

    public decimal CurrentCredits { get; init; }

    public decimal MinimumCredits { get; init; }

    public decimal MaximumCredits { get; init; }

    public decimal ProbationMaximumCredits { get; init; }

    public string StudentStatus { get; init; } = string.Empty;

    public IReadOnlyList<StudentRegistrationDto> CurrentRegistrations { get; init; } = [];

    public IReadOnlyList<OfferableCourseDto> AvailableCourses { get; init; } = [];
}