using CampusConnect.Application.DTOs.Enrollment;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;

namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Offering and registration queries that need EF projections. Declared in Application
/// and implemented in Infrastructure so related names and counts are resolved in SQL
/// rather than by loading entity graphs.
/// </summary>
public interface IRegistrationRepository
{
    /// <summary>The active semester flagged current, with today's window status.</summary>
    Task<RegistrationSemesterSnapshot?> GetCurrentSemesterAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Loads the student record the engine needs, or null when not found.</summary>
    Task<RegistrationStudentSnapshot?> GetStudentSnapshotAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>All open offerings in a semester, with seats and teacher resolved.</summary>
    Task<IReadOnlyList<OfferingSnapshot>> GetOfferingSnapshotsAsync(
        Guid semesterId,
        CancellationToken cancellationToken = default);

    /// <summary>Prerequisite rows for the given courses.</summary>
    Task<IReadOnlyList<PrerequisiteSnapshot>> GetPrerequisitesAsync(
        IReadOnlyCollection<Guid> courseIds,
        CancellationToken cancellationToken = default);

    /// <summary>Grades the student earned previously. Empty until Phase 8 adds results.</summary>
    Task<IReadOnlyList<PrerequisiteAttemptSnapshot>> GetCompletedAttemptsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Curriculum entries for a program, keyed by course id.</summary>
    Task<IReadOnlyList<CurriculumSnapshot>> GetCurriculumAsync(
        Guid programId,
        CancellationToken cancellationToken = default);

    /// <summary>Offering ids the student already holds an active registration for.</summary>
    Task<IReadOnlyList<Guid>> GetRegisteredOfferingIdsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>The student's current registrations, with display details.</summary>
    Task<IReadOnlyList<StudentRegistrationSnapshot>> GetStudentRegistrationsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);
}

/// <summary>Semester facts needed to decide whether registration is currently open.</summary>
public sealed record RegistrationSemesterSnapshot(
    Guid Id,
    string Name,
    bool IsRegistrationOpen,
    bool IsCurrent,
    bool IsActive,
    bool RegistrationOpenToday,
    bool DropWindowOpenToday);

/// <summary>Student facts needed by the rule engine, resolved in a single projection.</summary>
public sealed record RegistrationStudentSnapshot(
    Guid Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    Guid ProgramId,
    Domain.Enums.StudentStatus Status,
    decimal RegisteredCredits);