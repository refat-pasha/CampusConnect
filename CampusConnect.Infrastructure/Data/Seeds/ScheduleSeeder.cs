namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds a weekly timetable so scheduling is demonstrable on a fresh clone and so the
/// conflict detector can be checked against real, pre-existing bookings.
/// </summary>
/// <remarks>
/// The grid below is deliberately conflict-free under
/// <c>ScheduleConflictDetector</c>'s own rules: no teacher is double-booked, no room hosts
/// two classes at once, no two meetings of one offering overlap, the laboratory course sits
/// in the laboratory room, and every room is large enough for its section. Seeded data must
/// never contradict the rules the application enforces.
/// </remarks>
public sealed class ScheduleSeeder(AppDbContext db, ILogger<ScheduleSeeder> logger)
{
    /// <summary>
    /// Idempotent: skipped entirely once any schedule row exists, so an administrator's
    /// edits are never overwritten on restart.
    /// </summary>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.ClassSchedules.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        // The course code is reached through the navigation property, so the related Course
// must be included explicitly; a projection would translate it to SQL, but this
// dictionary is keyed in memory.
var offerings = await db.CourseOfferings
            .AsNoTracking()
            .Include(o => o.Course)
            .ToDictionaryAsync(o => o.Course.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var rooms = await db.Classrooms
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var plan = new (string CourseCode, string RoomCode, DayOfWeek Day, string Start, string End)[]
        {
            // First-year theory classes in the large lecture halls.
            ("CSE101", "A-201", DayOfWeek.Monday, "09:00", "10:30"),
            ("CSE101", "A-201", DayOfWeek.Wednesday, "11:00", "12:30"),
            ("CSE102", "A-201", DayOfWeek.Monday, "11:00", "12:30"),
            ("CSE201", "A-305", DayOfWeek.Tuesday, "09:00", "10:30"),
            ("CSE202", "A-201", DayOfWeek.Wednesday, "09:00", "10:30"),

            // Advanced sections are small (capacity 2) and belong to the second teacher.
            ("CSE301", "A-201", DayOfWeek.Tuesday, "11:00", "12:30"),
            ("CSE304", "A-305", DayOfWeek.Thursday, "09:00", "10:30"),
            ("CSE401", "A-201", DayOfWeek.Friday, "09:00", "10:30"),

            // The only laboratory course, therefore the only one that may use the lab room.
            ("CSE302", "L-102", DayOfWeek.Tuesday, "13:00", "15:00")
        };

        var added = 0;

        foreach (var (courseCode, roomCode, day, start, end) in plan)
        {
            // A slot is only created when both ends of the reference exist. Skipping quietly
            // keeps a partially seeded database from failing application startup.
            if (!offerings.TryGetValue(courseCode, out var offering) ||
                !rooms.TryGetValue(roomCode, out var room))
            {
                continue;
            }

            db.ClassSchedules.Add(new ClassSchedule
            {
                OfferingId = offering.Id,
                DayOfWeek = day,
                StartTime = TimeOnly.Parse(start),
                EndTime = TimeOnly.Parse(end),
                ClassroomId = room.Id,

                // Mirrors the room rather than defaulting, so the timetable reports the
                // room type the class actually meets in.
                RoomType = room.RoomType,
                IsActive = true
            });

            added++;
        }

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded {Count} class schedule(s) for the current semester.", added);
    }
}