using CampusConnect.Application.DTOs.Scheduling;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Application.Services.Scheduling;

public interface IScheduleService
{
    /// <summary>All slots for a semester, grouped into a weekly timetable.</summary>
    Task<TimetableDto> GetTimetableAsync(
        Guid? semesterId,
        CancellationToken cancellationToken = default);

    /// <summary>Timetable for one teacher.</summary>
    Task<TimetableDto> GetTeacherTimetableAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Timetable for one student's registered courses.</summary>
    Task<TimetableDto> GetStudentTimetableAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Runs conflict detection without saving anything.</summary>
    Task<ScheduleCheckDto> CheckConflictsAsync(
        ScheduleFormDto form,
        Guid? scheduleId,
        CancellationToken cancellationToken = default);

    /// <summary>Saves a slot, refusing to persist it when conflicts exist.</summary>
    Task<Result<ScheduleDto>> SaveAsync(
        ScheduleFormDto form,
        Guid? scheduleId,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Offerings available to schedule, for the form's picker.</summary>
    Task<IReadOnlyList<ScheduleOfferingOption>> GetOfferingsAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Scheduling use cases. This class contains no conflict logic of its own: it gathers data
/// and delegates every decision to <see cref="ScheduleConflictDetector"/>.
/// </summary>
public sealed class ScheduleService : IScheduleService
{
    private readonly IScheduleRepository _repository;

    public ScheduleService(IScheduleRepository repository) => _repository = repository;

    public async Task<IReadOnlyList<ScheduleOfferingOption>> GetOfferingsAsync(
        CancellationToken cancellationToken = default)
        => await _repository.GetOfferingOptionsAsync(null, cancellationToken);

    public async Task<TimetableDto> GetTimetableAsync(
        Guid? semesterId,
        CancellationToken cancellationToken = default)
    {
        var offerings = await _repository.GetOfferingOptionsAsync(semesterId, cancellationToken);

        if (offerings.Count == 0)
        {
            return new TimetableDto { Title = "Timetable" };
        }

        var offeringIds = offerings.Select(o => o.Id).ToHashSet();
        var slots = (await _repository.GetAllSlotsAsync(cancellationToken))
            .Where(s => offeringIds.Contains(s.OfferingId))
            .ToList();

        return BuildTimetable(
            "Institution timetable",
            await _repository.GetSlotsAsDtosAsync(slots.Select(s => s.ScheduleId).ToList(), cancellationToken));
    }

    public async Task<TimetableDto> GetTeacherTimetableAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => BuildTimetable(
            "My teaching timetable",
            await _repository.GetTeacherTimetableAsync(teacherId, cancellationToken));

    public async Task<TimetableDto> GetStudentTimetableAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
        => BuildTimetable(
            "My timetable",
            await _repository.GetStudentTimetableAsync(studentId, cancellationToken));

    public async Task<ScheduleCheckDto> CheckConflictsAsync(
        ScheduleFormDto form,
        Guid? scheduleId,
        CancellationToken cancellationToken = default)
    {
        var decision = await EvaluateAsync(form, scheduleId, cancellationToken);

        return new ScheduleCheckDto
        {
            IsValid = decision.IsValid,
            Summary = decision.DecisionSummary,
            Conflicts = [.. decision.Conflicts.Select(c => new RuleMessageDto(c.Code, c.Message))]
        };
    }

    public async Task<Result<ScheduleDto>> SaveAsync(
        ScheduleFormDto form,
        Guid? scheduleId,
        CancellationToken cancellationToken = default)
    {
        var decision = await EvaluateAsync(form, scheduleId, cancellationToken);

        // Re-checked here rather than only in the form: another administrator may have
        // booked the room since the page was rendered.
        if (!decision.IsValid)
        {
            return Result<ScheduleDto>.Fail(decision.Conflicts);
        }

        var schedule = scheduleId is { } existingId
            ? await _repository.GetScheduleEntityAsync(existingId, cancellationToken)
            : null;

        if (scheduleId is not null && schedule is null)
        {
            return Result<ScheduleDto>.Fail(
                Error.NotFound("schedule_not_found", "That class slot was not found."));
        }
        schedule ??= new ClassSchedule { OfferingId = form.OfferingId };

        schedule.DayOfWeek = form.DayOfWeek;
        schedule.StartTime = form.StartTime;
        schedule.EndTime = form.EndTime;
        schedule.ClassroomId = form.ClassroomId;
        schedule.IsActive = form.IsActive;

        var id = await _repository.SaveScheduleAsync(schedule, cancellationToken);

        var saved = (await _repository.GetSlotsAsDtosAsync([id], cancellationToken))
            .FirstOrDefault();

        return Result<ScheduleDto>.Success(saved ?? new ScheduleDto
        {
            Id = id,
            OfferingId = schedule.OfferingId,
            DayOfWeek = schedule.DayOfWeek,
            StartTime = schedule.StartTime,
            EndTime = schedule.EndTime
        });
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => await _repository.DeleteScheduleAsync(id, cancellationToken)
            ? Result.Success()
            : Result.Failure(Error.NotFound("schedule_not_found", "That class slot was not found."));

    /// <summary>
    /// Builds the detector's request from repository data. All conflict knowledge stays in
    /// <see cref="ScheduleConflictDetector"/>.
    /// </summary>
    private async Task<ScheduleDecision> EvaluateAsync(
        ScheduleFormDto form,
        Guid? scheduleId,
        CancellationToken cancellationToken)
    {
        var offerings = await _repository.GetOfferingOptionsAsync(null, cancellationToken);
        var offering = offerings.FirstOrDefault(o => o.Id == form.OfferingId);

        if (offering is null)
        {
            return new ScheduleDecision(false,
            [
                Error.NotFound("offering_not_found", "The selected course offering was not found.")
            ]);
        }

        var slots = await _repository.GetAllSlotsAsync(cancellationToken);

        // The chosen room may have no existing slots yet, so capacity and type come from a
        // dedicated lookup rather than from the slot list.
        var room = await _repository.GetClassroomAsync(form.ClassroomId, cancellationToken);

        // Reported here rather than letting the save fail on a foreign-key violation.
        if (room is null)
        {
            return new ScheduleDecision(false,
            [
                Error.NotFound("classroom_not_found", "The selected classroom was not found.")
            ]);
        }

        var request = new ScheduleRequest(
            scheduleId,
            offering.Id,
            offering.CourseCode,
            offering.SectionCode,
            offering.TeacherId,
            offering.TeacherName,
            form.ClassroomId,
            room.Code,
            room.Capacity,
            room.RoomType,
            offering.RequiresLabRoom ? RoomType.Lab : RoomType.Lecture,
            offering.Capacity,
            form.DayOfWeek,
            form.StartTime,
            form.EndTime,
            slots);

        return ScheduleConflictDetector.Evaluate(request);
    }

    /// <summary>Groups flat rows into Monday–Sunday order, dropping empty days.</summary>
    private static TimetableDto BuildTimetable(string title, IReadOnlyList<ScheduleDto> slots)
    {
        var days = slots
            .GroupBy(s => s.DayOfWeek)
            .OrderBy(g => ((int)g.Key + 6) % 7)
            .Select(g => new TimetableDay
            {
                Day = g.Key,
                Sessions = g.OrderBy(s => s.StartTime).ToList()
            })
            .ToList();

        return new TimetableDto { Title = title, Days = days };
    }
}