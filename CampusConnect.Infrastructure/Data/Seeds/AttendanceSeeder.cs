namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds past attendance sessions for the current semester so percentages, warnings and the
/// teacher report are meaningful on a fresh clone.
/// </summary>
/// <remarks>
/// Idempotent and skipped entirely once any session exists, so a teacher's real records are
/// never overwritten on restart. The pattern is deliberately imperfect — one student sits
/// well below the bar and one has an excused absence — because a demo dataset where every
/// student is at 100% proves nothing about the warning logic.
/// </remarks>
public sealed class AttendanceSeeder(AppDbContext db, ILogger<AttendanceSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.AttendanceSessions.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        // Only offerings that actually have registered students; a sheet with no roster is
        // not something a teacher could have produced.
        var offerings = await db.CourseOfferings
            .AsNoTracking()
            .Include(o => o.Course)
            .Where(o => db.CourseRegistrations.Any(r =>
                r.OfferingId == o.Id && r.Status == RegistrationStatus.Registered))
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sessions = new List<AttendanceSession>();
        var records = new List<StudentAttendance>();

        foreach (var offering in offerings)
        {
            var students = await db.CourseRegistrations
                .AsNoTracking()
                .Where(r => r.OfferingId == offering.Id &&
                            r.Status == RegistrationStatus.Registered)
                .OrderBy(r => r.StudentId)
                .Select(r => r.StudentId)
                .ToListAsync(cancellationToken);

            if (students.Count == 0)
            {
                continue;
            }

            // Six past weekly meetings, skipping the current week so nothing is dated ahead.
            for (var week = 6; week >= 1; week--)
            {
                var date = today.AddDays(-(7 * week));

                var session = new AttendanceSession
                {
                    OfferingId = offering.Id,
                    SessionDate = date,
                    StartTime = date.ToDateTime(new TimeOnly(9, 0)),
                    EndTime = date.ToDateTime(new TimeOnly(10, 30)),
                    IsFinalized = true,
                    Notes = week == 3 ? "Class started late due to a previous over-run." : null
                };

                sessions.Add(session);

                for (var index = 0; index < students.Count; index++)
                {
                    var studentId = students[index];

                    // Deterministic spread rather than Random(), so every clone of the repo
                    // produces the same demo figures and screenshots stay reproducible.
                    var status = StatusFor(week, index, students.Count);

                    records.Add(new StudentAttendance
                    {
                        // Session.Id is assigned in the constructor, so the record can be linked
                        // before the session is saved.
                        Session = session,
                        StudentId = studentId,
                        Status = status,
                        Remarks = status == AttendanceStatus.Excused ? "Medical note accepted." : null
                    });
                }
            }
        }

        if (sessions.Count == 0)
        {
            return;
        }

        db.AttendanceSessions.AddRange(sessions);
        db.StudentAttendances.AddRange(records);

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {Sessions} attendance session(s) with {Records} record(s).",
            sessions.Count, records.Count);
    }

    /// <summary>
    /// Assigns a plausible status. The first student of each offering is the chronic
    /// absentee (absent roughly every third class) so the low-attendance warning is
    /// demonstrable, and one student picks up an excused absence to show that excused time
    /// is excluded from the denominator.
    /// </summary>
    private static AttendanceStatus StatusFor(int week, int index, int studentCount)
    {
        // Chronic absentee: absent on weeks 5, 3 and 1.
        if (index == 0 && studentCount > 1 && week is 5 or 3 or 1)
        {
            return AttendanceStatus.Absent;
        }

        // One excused absence for the second student, to exercise the exclusion rule.
        if (index == 1 && studentCount > 2 && week == 4)
        {
            return AttendanceStatus.Excused;
        }

        // Parenthesised because `switch` is a contextual keyword: without them the compiler
        // tries to fold the pattern into the right-hand operand of the modulo.
        return ((week + index) % 7) switch
        {
            0 => AttendanceStatus.Late,
            5 => AttendanceStatus.Absent,
            _ => AttendanceStatus.Present
        };
    }
}