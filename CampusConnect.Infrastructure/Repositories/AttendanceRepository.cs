namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Attendance;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Attendance queries resolved as SQL projections inside the data layer.
/// </summary>
/// <remarks>
/// Percentages are deliberately NOT computed in SQL. The arithmetic and the standing rules
/// live in the pure <c>AttendanceCalculator</c> so they are unit-testable and identical
/// everywhere; this layer only returns the raw counts.
/// </remarks>
public sealed class AttendanceRepository(AppDbContext db) : IAttendanceRepository
{
    public async Task<IReadOnlyList<AttendanceRosterRow>> GetRosterAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        // Only actively registered students belong on the sheet. A dropped student must not
        // be marked absent, because they were never expected in the room.
        return await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.OfferingId == offeringId &&
                        r.Status == RegistrationStatus.Registered)
            .OrderBy(r => r.Student.StudentNumber)
            .Select(r => new AttendanceRosterRow(
                r.Id,
                r.StudentId,
                r.Student.StudentNumber,
                r.Student.FirstName + " " + r.Student.LastName))
            .ToListAsync(cancellationToken);
    }

    public async Task<AttendanceSessionEntity?> GetSessionAsync(
        Guid offeringId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var session = await db.AttendanceSessions
            .AsNoTracking()
            .Where(s => s.OfferingId == offeringId && s.SessionDate == date)
            .Select(s => new AttendanceSessionEntity
            {
                Id = s.Id,
                OfferingId = s.OfferingId,
                SessionDate = s.SessionDate,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                ClassScheduleId = s.ClassScheduleId,
                Notes = s.Notes,
                IsFinalized = s.IsFinalized
            })
            .FirstOrDefaultAsync(cancellationToken);

        return session;
    }

    public async Task<IReadOnlyList<AttendanceRecordSnapshot>> GetRecordsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        // Projected to the registration id rather than the student id, because the sheet is
        // driven by the roster and a record must land on the row the teacher is looking at.
        // The registration is recovered from the session's offering.
        return await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.SessionId == sessionId)
            .Select(a => new AttendanceRecordSnapshot(
                db.CourseRegistrations
                    .Where(r => r.StudentId == a.StudentId && r.OfferingId == a.Session.OfferingId)
                    .Select(r => (Guid?)r.Id)
                    .FirstOrDefault() ?? a.Id,
                a.Status,
                a.Remarks))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Creates the session on first save and updates it thereafter, then upserts each student's
    /// record. Re-taking a sheet overwrites the previous statuses rather than duplicating rows.
    /// </summary>
    public async Task<Guid> SaveSessionAsync(
        AttendanceSessionEntity input,
        IReadOnlyList<StudentAttendanceEntity> records,
        CancellationToken cancellationToken = default)
    {
        AttendanceSession session;

        if (input.Id is { } existingId)
        {
            session = await db.AttendanceSessions
                .FirstOrDefaultAsync(s => s.Id == existingId, cancellationToken)
                ?? throw new InvalidOperationException($"Attendance session {existingId} no longer exists.");
        }
        else
        {
            session = new AttendanceSession
            {
                OfferingId = input.OfferingId,
                SessionDate = input.SessionDate
            };

            db.AttendanceSessions.Add(session);
        }

        session.StartTime = input.StartTime;
        session.EndTime = input.EndTime;
        session.Notes = input.Notes;
        session.ClassScheduleId = input.ClassScheduleId;
        session.IsFinalized = input.IsFinalized;

        // The session needs its key before records can reference it.
        await db.SaveChangesAsync(cancellationToken);

        var existingRecords = await db.StudentAttendances
            .Where(a => a.SessionId == session.Id)
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);

        foreach (var record in records)
        {
            if (existingRecords.TryGetValue(record.StudentId, out var entity))
            {
                entity.Status = record.Status;
                entity.Remarks = record.Remarks;
            }
            else
            {
                db.StudentAttendances.Add(new StudentAttendance
                {
                    SessionId = session.Id,
                    StudentId = record.StudentId,
                    Status = record.Status,
                    Remarks = record.Remarks
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return session.Id;
    }

    public async Task<IReadOnlyList<AttendanceSessionDto>> GetSessionHistoryAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        return await db.AttendanceSessions
            .AsNoTracking()
            .Where(s => s.OfferingId == offeringId)
            .OrderByDescending(s => s.SessionDate)
            .Select(s => new AttendanceSessionDto
            {
                SessionId = s.Id,
                SessionDate = s.SessionDate,
                TimeRange = s.StartTime.ToString("HH\\:mm") + "–" + s.EndTime.ToString("HH\\:mm"),
                IsFinalized = s.IsFinalized,
                MarkedCount = s.Records.Count,

                // Late counts as present here because the teacher is looking at the headcount,
                // not the percentage.
                PresentCount = s.Records.Count(r =>
                    r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.Late),
                AbsentCount = s.Records.Count(r => r.Status == AttendanceStatus.Absent)
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Counts one student's statuses in one course. Held is the number of sessions, so a
    /// session with no record for this student still counts against them — an unmarked
    /// session is an absence until a teacher says otherwise.
    /// </summary>
    public async Task<CourseAttendanceCounts> GetCourseCountsAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var held = await db.AttendanceSessions
            .CountAsync(s => s.OfferingId == offeringId, cancellationToken);

        var counts = await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Session.OfferingId == offeringId)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountOf(AttendanceStatus status) =>
            counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;

        return new CourseAttendanceCounts(
            held,
            CountOf(AttendanceStatus.Present),
            CountOf(AttendanceStatus.Late),
            CountOf(AttendanceStatus.Absent),
            CountOf(AttendanceStatus.Excused),
            CountOf(AttendanceStatus.NotRecorded));
    }
public async Task<IReadOnlyList<CourseAttendanceDto>> GetStudentCoursesAsync(
        Guid studentId,
        decimal minRequired,
        CancellationToken cancellationToken = default)
    {
        var offerings = await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Status == RegistrationStatus.Registered)
            .OrderBy(r => r.Offering.Course.Code)
            .Select(r => new
            {
                r.OfferingId,
                r.Offering.Course.Code,
                r.Offering.Course.Title,
                r.Offering.SectionCode
            })
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return [];
        }

        var offeringIds = offerings.Select(o => o.OfferingId).ToList();

        // Two grouped queries rather than one query per course, so the student's dashboard is
        // a fixed number of round trips however many courses they are taking.
        var heldByOffering = await db.AttendanceSessions
            .AsNoTracking()
            .Where(s => offeringIds.Contains(s.OfferingId))
            .GroupBy(s => s.OfferingId)
            .Select(g => new { OfferingId = g.Key, Held = g.Count() })
            .ToDictionaryAsync(x => x.OfferingId, x => x.Held, cancellationToken);

        var counts = await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.StudentId == studentId && offeringIds.Contains(a.Session.OfferingId))
            .GroupBy(a => new { a.Session.OfferingId, a.Status })
            .Select(g => new { g.Key.OfferingId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return offerings.Select(o =>
        {
            int CountOf(AttendanceStatus status) => counts
                .FirstOrDefault(c => c.OfferingId == o.OfferingId && c.Status == status)?.Count ?? 0;

            var summary = AttendanceCalculator.Evaluate(
                new AttendanceCounts(
                    heldByOffering.GetValueOrDefault(o.OfferingId),
                    CountOf(AttendanceStatus.Present),
                    CountOf(AttendanceStatus.Absent),
                    CountOf(AttendanceStatus.Late),
                    CountOf(AttendanceStatus.Excused)),
                minRequired);

            return new CourseAttendanceDto
            {
                OfferingId = o.OfferingId,
                CourseCode = o.Code,
                CourseTitle = o.Title,
                SectionCode = o.SectionCode,
                Held = summary.Held,
                Attended = summary.Attended,
                Absent = summary.Absent,
                Late = summary.Late,
                Excused = summary.Excused,
                Percentage = summary.Percentage,
                Standing = summary.Standing,
                Message = summary.Message
            };
        }).ToList();
    }

    public async Task<CourseAttendanceReportDto> GetCourseReportAsync(
        Guid offeringId,
        decimal minRequired,
        CancellationToken cancellationToken = default)
    {
        var offering = await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Id == offeringId)
            .Select(o => new { o.Id, o.Course.Code, o.Course.Title, o.SectionCode })
            .FirstOrDefaultAsync(cancellationToken);

        if (offering is null)
        {
            return new CourseAttendanceReportDto();
        }

        var roster = await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.OfferingId == offeringId && r.Status == RegistrationStatus.Registered)
            .OrderBy(r => r.Student.StudentNumber)
            .Select(r => new { r.StudentId, r.Student.StudentNumber, r.Student.FirstName, r.Student.LastName })
            .ToListAsync(cancellationToken);

        var held = await db.AttendanceSessions.CountAsync(s => s.OfferingId == offeringId, cancellationToken);

        // Ordered by date so the streak calculation below walks the semesters in real order.
        var records = await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.Session.OfferingId == offeringId)
            .OrderBy(a => a.Session.SessionDate)
            .Select(a => new { a.StudentId, a.Status })
            .ToListAsync(cancellationToken);

        var students = roster.Select(student =>
        {
            var own = records.Where(r => r.StudentId == student.StudentId).ToList();

            var summary = AttendanceCalculator.Evaluate(
                new AttendanceCounts(
                    held,
                    own.Count(r => r.Status == AttendanceStatus.Present),
                    own.Count(r => r.Status == AttendanceStatus.Absent),
                    own.Count(r => r.Status == AttendanceStatus.Late),
                    own.Count(r => r.Status == AttendanceStatus.Excused)),
                minRequired);

            return new StudentAttendanceReportRowDto
            {
                StudentId = student.StudentId,
                StudentNumber = student.StudentNumber,
                StudentName = student.FirstName + " " + student.LastName,
                Held = summary.Held,
                Attended = summary.Attended,
                Percentage = summary.Percentage,
                Standing = summary.Standing,
                Message = summary.Message,
                LongestAbsenceStreak = LongestAbsenceStreak(own.Select(r => r.Status))
            };
        }).ToList();

        return new CourseAttendanceReportDto
        {
            OfferingId = offering.Id,
            CourseCode = offering.Code,
            CourseTitle = offering.Title,
            SectionCode = offering.SectionCode,
            SessionsHeld = held,
            Students = students
        };
    }

    public async Task<AttendanceOfferingSnapshot?> GetOfferingAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Id == offeringId)
            .Select(o => new AttendanceOfferingSnapshot(
                o.Id,
                o.Course.Code,
                o.Course.Title,
                o.SectionCode,
                o.TeacherId,
                o.Teacher.FirstName + " " + o.Teacher.LastName,
                o.EnrolledCount))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AttendanceStudentSnapshot?> GetStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new AttendanceStudentSnapshot(
                s.Id,
                s.StudentNumber,
                s.FirstName + " " + s.LastName))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountSessionsAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
        => db.AttendanceSessions.CountAsync(s => s.OfferingId == offeringId, cancellationToken);

    public async Task<IReadOnlyList<AttendanceOfferingSnapshot>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.TeacherId == teacherId && o.IsActive)
            .OrderBy(o => o.Course.Code)
            .Select(o => new AttendanceOfferingSnapshot(
                o.Id,
                o.Course.Code,
                o.Course.Title,
                o.SectionCode,
                o.TeacherId,
                o.Teacher.FirstName + " " + o.Teacher.LastName,
                o.EnrolledCount))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Longest run of consecutive absences. Catches a student who stopped attending before
    /// their overall percentage visibly collapses.
    /// </summary>
    private static int LongestAbsenceStreak(IEnumerable<AttendanceStatus> statuses)
    {
        var longest = 0;
        var current = 0;

        foreach (var status in statuses)
        {
            if (status != AttendanceStatus.Absent)
            {
                current = 0;
                continue;
            }

            current++;
            longest = Math.Max(longest, current);
        }

        return longest;
    }
}