namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Enrollment;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds course registrations, which every later seeder depends on: a timetable needs no
/// roster, but attendance, assignments and results are all meaningless without enrolled
/// students.
/// </summary>
/// <remarks>
/// Registrations are created by calling the real <see cref="RegistrationService"/>, not by
/// inserting rows directly. That way a fresh clone can never produce registration data that
/// the application's own rules would have rejected — the demo dataset and the rule engine
/// cannot drift apart.
/// <para>
/// If a student is blocked by a rule (a prerequisite, a credit cap, a closed registration
/// window) the attempt is logged and skipped rather than failing startup. A partially seeded
/// demo is far better than a database that will not come up at all.
/// </para>
/// </remarks>
public sealed class RegistrationSeeder(
    AppDbContext db,
    IRegistrationService registrationService,
    ILogger<RegistrationSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.CourseRegistrations.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var semester = await db.Semesters
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IsCurrent, cancellationToken);

        if (semester is null)
        {
            logger.LogWarning("No current semester; skipping registration seeding.");
            return;
        }

        var students = (await db.Students
            .AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.StudentNumber)
            .Select(s => new { s.Id, s.StudentNumber, s.Status })
            .ToListAsync(cancellationToken))
            .Select(s => new StudentSeed(s.Id, s.StudentNumber, s.Status))
            .ToList();

        var offerings = (await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.SemesterId == semester.Id && o.IsActive)
            .OrderBy(o => o.Course.Level).ThenBy(o => o.Course.Code)
            .Select(o => new { o.Id, o.Course.Code, o.Course.Level, o.Capacity })
            .ToListAsync(cancellationToken))
            .Select(o => new OfferingSeed(o.Id, o.Code, o.Level, o.Capacity))
            .ToList();

        if (students.Count == 0 || offerings.Count == 0)
        {
            return;
        }

        var registered = 0;
        var skipped = 0;

        foreach (var student in students)
        {
            // Each student takes the intro courses plus a couple of higher-level ones, which
            // keeps them clear of the credit cap while still exercising level-based rules.
            foreach (var offering in offerings.Where(o => IsAppropriateFor(student, o)).Take(CoursesPerStudent))
            {
                var result = await registrationService.RegisterAsync(
                    student.Id, offering.Id, cancellationToken);

                if (result.IsSuccess)
                {
                    registered++;
                }
                else
                {
                    skipped++;
                    logger.LogDebug(
                        "{Student} was not registered for {Course}: {Reason}",
                        student.StudentNumber,
                        offering.Code,
                        result.Error!.Message);
                }
            }
        }

        logger.LogInformation(
            "Seeded {Registered} registration(s); {Skipped} skipped by business rules.",
            registered,
            skipped);
    }

    /// <summary>How many courses each seeded student takes.</summary>
    private const int CoursesPerStudent = 4;

    /// <summary>Minimum course level a probationary student is prevented from taking.</summary>
    private const int AdvancedLevel = 300;

    /// <summary>
    /// Introductory offerings are open to everyone. A 300+ level course is withheld from a
    /// student on academic probation, which keeps the standing rule observable in the demo
    /// without blocking the student out of registration entirely.
    /// </summary>
    private static bool IsAppropriateFor(StudentSeed student, OfferingSeed offering) =>
        student.Status == StudentStatus.Active || offering.Level < AdvancedLevel;

    private sealed record StudentSeed(Guid Id, string StudentNumber, StudentStatus Status);

    private sealed record OfferingSeed(Guid Id, string Code, int Level, int Capacity);
}