namespace CampusConnect.Application.Services.Exams;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using Microsoft.Extensions.Logging;

public interface IExamService
{
    /// <summary>Exams a teacher owns.</summary>
    Task<IReadOnlyList<ExamDto>> GetTeacherExamsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Creates or updates an exam, refusing to double-book a room or invigilator.</summary>
    Task<Result<ExamDto>> SaveExamAsync(
        Guid teacherId,
        ExamFormDto form,
        CancellationToken cancellationToken = default);

    /// <summary>A student's published exam timetable.</summary>
    Task<StudentExamListDto> GetStudentExamsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Pickers for the exam form: this teacher's sections, rooms and invigilators.</summary>
    Task<ExamOptionSet> GetOptionsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Exam scheduling use cases. Holds no overlap logic of its own: every clash decision is
/// delegated to the pure <see cref="ExamConflictDetector"/>.
/// </summary>
public sealed class ExamService(
    IExamRepository _repository,
    Microsoft.Extensions.Options.IOptions<Options.AttendancePolicyOptions> _attendancePolicy,
    ILogger<ExamService> _logger)
    : IExamService
{
    public async Task<IReadOnlyList<ExamDto>> GetTeacherExamsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => await _repository.GetTeacherExamsAsync(teacherId, cancellationToken);

    public async Task<Result<ExamDto>> SaveExamAsync(
        Guid teacherId,
        ExamFormDto form,
        CancellationToken cancellationToken = default)
    {
        // Ownership is verified server-side: a teacher must not schedule exams on a section
        // they do not own, however the request was crafted.
        if (!await _repository.IsTeacherOwnerOfOfferingAsync(teacherId, form.OfferingId, cancellationToken))
        {
            return Result<ExamDto>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        // An edit must also be checked against the exam's OWN offering, not just the one the
        // form claims. Both ids arrive from the client: checking only form.OfferingId let any
        // teacher retitle, reschedule, cancel or publish an exam belonging to a section they do
        // not teach, simply by posting that exam's id alongside an offering id they do own.
        // The assignment module already branches this way on its edit path; exams did not.
        if (form.Id is { } editingExamId)
        {
            var target = await _repository.GetExamOfferingIdAsync(editingExamId, cancellationToken);

            if (target is null)
            {
                return Result<ExamDto>.Fail(
                    Error.NotFound("exam_not_found", "That exam was not found."));
            }

            if (target != form.OfferingId
                || !await _repository.IsTeacherOwnerOfOfferingAsync(teacherId, target.Value, cancellationToken))
            {
                _logger.LogWarning(
                    "Teacher {TeacherId} tried to edit exam {ExamId} belonging to another section.",
                    teacherId, editingExamId);

                return Result<ExamDto>.Fail(Error.Forbidden(
                    "not_exam_owner", "You are not the teacher for the section this exam belongs to."));
            }
        }

        var existing = await _repository.GetAllExamSlotsAsync(cancellationToken);

        var decision = ExamConflictDetector.Evaluate(new ExamScheduleRequest(
            form.Id,
            form.StartsAt,
            form.EndsAt,
            form.ClassroomId,
            form.InvigilatorId,
            existing.Select(e => new ExistingExamSlot(
                e.ExamId, e.Title, e.StartsAt, e.EndsAt, e.ClassroomId, e.InvigilatorId)).ToList()));

        if (!decision.CanSchedule)
        {
            return Result<ExamDto>.Fail(decision.Violations);
        }

        var id = await _repository.SaveExamAsync(
            new ExamWriteModel
            {
                Id = form.Id,
                OfferingId = form.OfferingId,
                Title = form.Title.Trim(),
                ExamType = form.ExamType,
                StartsAt = form.StartsAt,
                EndsAt = form.EndsAt,
                ClassroomId = form.ClassroomId,
                InvigilatorId = form.InvigilatorId,
                RequiresAttendanceEligibility = form.RequiresAttendanceEligibility,
                Status = form.Status,
                Notes = string.IsNullOrWhiteSpace(form.Notes) ? null : form.Notes.Trim()
            },
            cancellationToken);

        _logger.LogInformation(
            "Exam {Action} by teacher {TeacherId}: offering {OfferingId}, {Start}-{End}.",
            form.Id is null ? "scheduled" : "updated", teacherId, form.OfferingId,
            form.StartsAt, form.EndsAt);

        var saved = await _repository.GetExamAsync(id, cancellationToken);

        return Result<ExamDto>.Success(saved ?? new ExamDto
        {
            Id = id,
            OfferingId = form.OfferingId,
            Title = form.Title,
            StartsAt = form.StartsAt,
            EndsAt = form.EndsAt
        });
    }

    public async Task<StudentExamListDto> GetStudentExamsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // The same configured threshold the attendance screen warns against, so a student
        // cannot be "below the minimum" on one page and eligible to sit on another.
        var exams = await _repository.GetStudentExamsAsync(
            studentId,
            _attendancePolicy.Value.MinimumRequiredPercentage,
            cancellationToken);

        return new StudentExamListDto { Exams = exams };
    }

    /// <summary>
    /// Pickers for the exam form. Offerings are scoped to the teacher's own sections, so the
    /// form cannot offer a section they do not teach.
    /// </summary>
    public Task<ExamOptionSet> GetOptionsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => _repository.GetExamOptionsAsync(teacherId, cancellationToken);
}