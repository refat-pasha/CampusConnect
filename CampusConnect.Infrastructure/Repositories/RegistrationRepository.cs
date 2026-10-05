using CampusConnect.Application.DTOs.Enrollment;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.Enrollment;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Repositories;

/// <summary>Offering and registration queries resolved as SQL projections.</summary>
public sealed class RegistrationRepository(AppDbContext db) : IRegistrationRepository
{
    public async Task<RegistrationSemesterSnapshot?> GetCurrentSemesterAsync(
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return await db.Semesters
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.StartDate)
            .Select(s => new RegistrationSemesterSnapshot(
                s.Id,
                s.Name,
                s.IsRegistrationOpen,
                s.IsCurrent,
                s.IsActive,

                // Open when the emergency override is set, or the date window covers today.
                s.IsRegistrationOpen ||
                    (today >= s.RegistrationStart && today <= s.RegistrationEnd),
                today >= s.DropStart && today <= s.DropEnd))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<RegistrationStudentSnapshot?> GetStudentSnapshotAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new RegistrationStudentSnapshot(
                s.Id,
                s.StudentNumber,
                s.FirstName,
                s.LastName,
                s.ProgramId,
                s.Status,

                // Only live registrations count toward the load. Dropped and waitlisted
                // rows must not inflate the total.
                db.CourseRegistrations
                    .Where(r => r.StudentId == s.Id &&
                                r.Status == Domain.Enums.RegistrationStatus.Registered)
                    .Sum(r => (decimal?)r.CreditHours) ?? 0m))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Offerings for a semester with everything the rule engine needs, loaded in one
    /// query so evaluating forty course options does not become a hundred round trips.
    /// </summary>
    public async Task<IReadOnlyList<OfferingSnapshot>> GetOfferingSnapshotsAsync(
        Guid semesterId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.SemesterId == semesterId && o.IsActive)
            .OrderBy(o => o.Course.Code)
            .Select(o => new OfferingSnapshot(
                o.Id,
                o.CourseId,
                o.Course.Code,
                o.Course.Title,
                o.Course.CreditHours,
                o.Course.Level,
                o.SectionCode,
                o.Teacher.FirstName + " " + o.Teacher.LastName,
                o.Capacity - o.EnrolledCount,
                o.DeliveryMode.ToString(),
                o.IsActive &&
                    (o.Status == OfferingStatus.Planned || o.Status == OfferingStatus.Ongoing)))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Prerequisite rows for the courses appearing in the given offerings.</summary>
    public async Task<IReadOnlyList<PrerequisiteSnapshot>> GetPrerequisitesAsync(
        IReadOnlyCollection<Guid> courseIds,
        CancellationToken cancellationToken = default)
    {
        if (courseIds.Count == 0)
        {
            return [];
        }

        return await db.CoursePrerequisites
            .AsNoTracking()
            .Where(p => courseIds.Contains(p.CourseId))
            .Select(p => new PrerequisiteSnapshot(
                p.CourseId,
                p.PrerequisiteCourseId,
                p.PrerequisiteCourse.Code,
                p.PrerequisiteCourse.Title,
                p.MinimumGradePoint))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Grades the student earned in previous offerings, reduced to one entry per course.
    /// </summary>
    /// <remarks>
    /// Only published results count. An unpublished mark is still being marked, and letting it
    /// satisfy a prerequisite would let a student register for a course whose prerequisite the
    /// teacher has not finished grading.
    /// <para>
    /// A course appears once, carrying the student's best attempt. Where a course was retaken
    /// the later attempt supersedes the earlier one, so taking the maximum is both the
    /// conventional rule and the one a student would expect.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<PrerequisiteAttemptSnapshot>> GetCompletedAttemptsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // ResultStatus is Published for a pass and Failed for a fail, so any published
        // attempt means the course was passed at least once.
        var rows = await db.CourseResults
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.IsPublished)
            .GroupBy(r => r.Offering.CourseId)
            .Select(g => new
            {
                CourseId = g.Key,

                // A result with no grade point yet still counts as attempted but ungraded,
                // so 0 is used rather than dropping the row and losing the "taken" fact.
                GradePoint = g.Max(r => r.GradePoint ?? 0m),

                Passed = g.Max(r => r.Status == Domain.Enums.ResultStatus.Published ? 1 : 0) == 1
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PrerequisiteAttemptSnapshot(r.CourseId, r.GradePoint, r.Passed))
            .ToList();
    }

    /// <summary>Curriculum entries for a program, so the engine can advise on semester fit.</summary>
    public async Task<IReadOnlyList<CurriculumSnapshot>> GetCurriculumAsync(
        Guid programId,
        CancellationToken cancellationToken = default)
    {
        return await db.ProgramCourses
            .AsNoTracking()
            .Where(pc => pc.ProgramId == programId)
            .Select(pc => new CurriculumSnapshot(pc.CourseId, pc.SemesterNumber))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Offering ids the student already has an active registration for.</summary>
    public async Task<IReadOnlyList<Guid>> GetRegisteredOfferingIdsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.StudentId == studentId &&
                        r.Status == Domain.Enums.RegistrationStatus.Registered)
            .Select(r => r.OfferingId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Current registrations with the details the student's list page shows.</summary>
    public async Task<IReadOnlyList<StudentRegistrationSnapshot>> GetStudentRegistrationsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.StudentId == studentId &&
                        r.Status == Domain.Enums.RegistrationStatus.Registered)
            .OrderBy(r => r.Offering.Course.Code)
            .Select(r => new StudentRegistrationSnapshot(
                r.Id,
                r.OfferingId,
                r.Offering.Course.Code,
                r.Offering.Course.Title,
                r.CreditHours,
                r.Offering.SectionCode,
                r.Offering.Teacher.FirstName + " " + r.Offering.Teacher.LastName,
                r.Status.ToString(),
                r.RegisteredAt,
                (DateTime?)r.DroppedAt))
            .ToListAsync(cancellationToken);
    }
}
