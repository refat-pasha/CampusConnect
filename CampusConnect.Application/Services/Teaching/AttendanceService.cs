namespace CampusConnect.Application.Services.Teaching;

using CampusConnect.Application.DTOs.Attendance;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Options;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Attendance use cases. Like the scheduling and registration services this class holds no
/// percentage arithmetic of its own: it gathers data and delegates every calculation to the
/// pure <see cref="AttendanceCalculator"/>.
/// </summary>
public interface IAttendanceService
{
    /// <summary>The sheet a teacher edits: roster, prior records, and per-student context.</summary>
    Task<Result<AttendanceSheetDto>> GetSheetAsync(
        Guid teacherId,
        Guid offeringId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    /// <summary>Records a whole sheet. Validates ownership and roster membership.</summary>
    Task<Result<Guid>> SaveSheetAsync(
        Guid teacherId,
        AttendanceSheetFormDto form,
        CancellationToken cancellationToken = default);

    /// <summary>A student's attendance across all their registered courses.</summary>
    Task<StudentAttendanceSummaryDto> GetStudentSummaryAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The class attendance report for one offering, scoped to the teacher who owns it.
    /// <para>
    /// The teacher id is a parameter rather than read from the caller, matching
    /// <see cref="GetSheetAsync"/>: this action is reachable by any authenticated teacher, so
    /// without the ownership test one teacher could read the roster and attendance record of
    /// every other section in the institution by editing the query string.
    /// </para>
    /// </summary>
    Task<Result<CourseAttendanceReportDto>> GetCourseReportAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Sessions already recorded for an offering, newest first. Owner-scoped.</summary>
    Task<Result<IReadOnlyList<AttendanceSessionDto>>> GetSessionHistoryAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Offerings a teacher owns, for the attendance landing page.</summary>
    Task<IReadOnlyList<AttendanceOfferingSnapshot>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Sessions already held for an offering.</summary>
    Task<int> CountSessionsAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);
}

public sealed class AttendanceService : IAttendanceService
{
    private readonly IAttendanceRepository _repository;
    private readonly AttendancePolicyOptions _policy;
    private readonly ILogger<AttendanceService> _logger;

    public AttendanceService(
        IAttendanceRepository repository,
        IOptions<AttendancePolicyOptions> policy,
        ILogger<AttendanceService> logger)
    {
        _repository = repository;
        _policy = policy.Value;
        _logger = logger;
    }

    private decimal MinimumRequired => _policy.MinimumRequiredPercentage;

    public async Task<Result<AttendanceSheetDto>> GetSheetAsync(
        Guid teacherId,
        Guid offeringId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var offering = await _repository.GetOfferingAsync(offeringId, cancellationToken);

        if (offering is null)
        {
            return Result<AttendanceSheetDto>.Fail(
                Error.NotFound("offering_not_found", "That course offering was not found."));
        }

        // A teacher may only mark attendance for a section they actually teach. Ownership is
        // resolved server-side; the caller never supplies the teacher id.
        if (offering.TeacherId != teacherId)
        {
            _logger.LogWarning(
                "Teacher {TeacherId} attempted to open the attendance sheet for offering {OfferingId}.",
                teacherId, offeringId);

            return Result<AttendanceSheetDto>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        var roster = await _repository.GetRosterAsync(offeringId, cancellationToken);
        var session = await _repository.GetSessionAsync(offeringId, date, cancellationToken);

        var existing = session?.Id is { } sessionId
            ? (await _repository.GetRecordsAsync(sessionId, cancellationToken))
                .ToDictionary(r => r.RegistrationId)
            : [];

        var sessionsHeld = await _repository.CountSessionsAsync(offeringId, cancellationToken);

        var rows = new List<AttendanceSheetRowDto>(roster.Count);

        foreach (var student in roster)
        {
            // The student's running percentage is shown on the row so a teacher marking a
            // chronic absentee can see the history without opening another screen.
            var prior = await _repository.GetCourseCountsAsync(
                student.StudentId, offeringId, cancellationToken);

            var summary = AttendanceCalculator.Evaluate(
                new AttendanceCounts(
                    prior.Held,
                    prior.Present,
                    prior.Absent,
                    prior.Late,
                    prior.Excused),
                MinimumRequired);

            existing.TryGetValue(student.RegistrationId, out var record);

            rows.Add(new AttendanceSheetRowDto
            {
                RegistrationId = student.RegistrationId,
                StudentId = student.StudentId,
                StudentNumber = student.StudentNumber,
                StudentName = student.StudentName,
                Status = record?.Status ?? AttendanceStatus.NotRecorded,
                Remarks = record?.Remarks,
                CoursePercentage = summary.Percentage
            });
        }

        return Result<AttendanceSheetDto>.Success(new AttendanceSheetDto
        {
            SessionId = session?.Id ?? Guid.Empty,
            OfferingId = offering.Id,
            CourseCode = offering.CourseCode,
            CourseTitle = offering.CourseTitle,
            SectionCode = offering.SectionCode,
            TeacherName = offering.TeacherName,
SessionDate = date,
            TimeRange = session is null
                ? string.Empty
                : $"{session.StartTime:HH\\:mm}–{session.EndTime:HH\\:mm}",
            Exists = session is not null,
            IsFinalized = session?.IsFinalized ?? false,
            SessionsHeld = sessionsHeld,
            Rows = rows
        });
    }
public async Task<Result<Guid>> SaveSheetAsync(
        Guid teacherId,
        AttendanceSheetFormDto form,
        CancellationToken cancellationToken = default)
    {
        var offering = await _repository.GetOfferingAsync(form.OfferingId, cancellationToken);

        if (offering is null)
        {
            return Result<Guid>.Fail(
                Error.NotFound("offering_not_found", "That course offering was not found."));
        }

        if (offering.TeacherId != teacherId)
        {
            _logger.LogWarning(
                "Teacher {TeacherId} attempted to save attendance for offering {OfferingId}.",
                teacherId, form.OfferingId);

            return Result<Guid>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        if (form.EndTime <= form.StartTime)
        {
            return Result<Guid>.Fail(
                Error.Validation("invalid_time_range", "The session must end after it starts."));
        }

        if (form.SessionDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return Result<Guid>.Fail(
                Error.Validation("future_session", "Attendance cannot be recorded for a future date."));
        }

        // Only students actually on the roster may be marked. Without this a crafted form
        // could write an attendance record for someone not enrolled in the section.
        var roster = await _repository.GetRosterAsync(form.OfferingId, cancellationToken);
        var allowed = roster.ToDictionary(r => r.RegistrationId, r => r.StudentId);

        var records = new List<StudentAttendanceEntity>();
        var violations = new List<Error>();

        foreach (var entry in form.Entries)
        {
            if (!allowed.TryGetValue(entry.RegistrationId, out var studentId))
            {
                violations.Add(Error.Validation(
                    "unknown_registration",
                    "A roster entry on this sheet does not belong to this section."));

                continue;
            }

            records.Add(new StudentAttendanceEntity
            {
                StudentId = studentId,
                Status = entry.Status,
                Remarks = string.IsNullOrWhiteSpace(entry.Remarks) ? null : entry.Remarks.Trim()
            });
        }

        // Every violation is reported, not just the first, so a teacher fixes the whole
        // sheet in one pass instead of resubmitting to discover the next problem.
        if (violations.Count > 0)
        {
            return Result<Guid>.Fail(violations);
        }

        var session = new AttendanceSessionEntity
        {
            Id = form.SessionId == Guid.Empty ? null : form.SessionId,
            OfferingId = form.OfferingId,
            SessionDate = form.SessionDate,

            // The date and time are combined once, here, so every record carries the same
            // timestamp basis and cannot drift across midnight.
            StartTime = form.SessionDate.ToDateTime(form.StartTime),
            EndTime = form.SessionDate.ToDateTime(form.EndTime),
            ClassScheduleId = form.ClassScheduleId,
            Notes = string.IsNullOrWhiteSpace(form.Notes) ? null : form.Notes.Trim(),
            IsFinalized = form.IsFinalized
        };

        var savedId = await _repository.SaveSessionAsync(session, records, cancellationToken);

        _logger.LogInformation(
            "Attendance saved for offering {OfferingId} on {Date}: {Count} record(s), finalized={Finalized}.",
            form.OfferingId, form.SessionDate, records.Count, form.IsFinalized);

        return Result<Guid>.Success(savedId);
    }

    public async Task<StudentAttendanceSummaryDto> GetStudentSummaryAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var student = await _repository.GetStudentAsync(studentId, cancellationToken);

        if (student is null)
        {
            return new StudentAttendanceSummaryDto { StudentId = studentId };
        }

        var courses = await _repository.GetStudentCoursesAsync(
            studentId, MinimumRequired, cancellationToken);

        // Course-weighted, so a course that met once does not outvote a semester of daily
        // classes. Zero held sessions across every course means "no data yet", not 0%.
        var countable = courses.Sum(c => c.Held - c.Excused);
        var attended = courses.Sum(c => c.Attended);

        var overall = countable == 0
            ? 100m
            : Math.Round(attended * 100m / countable, 2, MidpointRounding.AwayFromZero);

        return new StudentAttendanceSummaryDto
        {
            StudentId = studentId,
            StudentNumber = student.StudentNumber,
            StudentName = student.FullName,
            Courses = courses,
            OverallPercentage = overall,
            AtRiskCourses = courses.Count(c =>
                c.Standing is AttendanceStanding.AtRisk or AttendanceStanding.Critical),
            TotalSessionsHeld = courses.Sum(c => c.Held)
        };
    }

    public async Task<Result<CourseAttendanceReportDto>> GetCourseReportAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsOwnerAsync(teacherId, offeringId, nameof(GetCourseReportAsync), cancellationToken))
        {
            return Result<CourseAttendanceReportDto>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        return Result<CourseAttendanceReportDto>.Success(
            await _repository.GetCourseReportAsync(offeringId, MinimumRequired, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<AttendanceSessionDto>>> GetSessionHistoryAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsOwnerAsync(teacherId, offeringId, nameof(GetSessionHistoryAsync), cancellationToken))
        {
            return Result<IReadOnlyList<AttendanceSessionDto>>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        return Result<IReadOnlyList<AttendanceSessionDto>>.Success(
            await _repository.GetSessionHistoryAsync(offeringId, cancellationToken));
    }

    /// <summary>
    /// Single ownership check for the read-only report paths, so the rule lives in one place
    /// and cannot drift between actions again.
    /// </summary>
    private async Task<bool> IsOwnerAsync(
        Guid teacherId,
        Guid offeringId,
        string operation,
        CancellationToken cancellationToken)
    {
        var offering = await _repository.GetOfferingAsync(offeringId, cancellationToken);

        if (offering is not null && offering.TeacherId == teacherId)
        {
            return true;
        }

        _logger.LogWarning(
            "Teacher {TeacherId} attempted {Operation} on offering {OfferingId} they do not own.",
            teacherId, operation, offeringId);

        return false;
    }

    /// <summary>
    /// Offerings taught by this teacher, resolved server-side. The teacher id is a
    /// parameter rather than taken from the caller so ownership can never be spoofed.
    /// </summary>
    public Task<IReadOnlyList<AttendanceOfferingSnapshot>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => _repository.GetTeacherOfferingsAsync(teacherId, cancellationToken);

    public Task<int> CountSessionsAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
        => _repository.CountSessionsAsync(offeringId, cancellationToken);
}