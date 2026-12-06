using CampusConnect.Application.DTOs.Scheduling;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Schedule queries that need EF projections: offerings for the admin picker, existing
/// slots for conflict detection, and timetables for each audience.
/// </summary>
public interface IScheduleRepository
{
    /// <summary>Offerings selectable when creating a slot.</summary>
    Task<IReadOnlyList<ScheduleOfferingOption>> GetOfferingOptionsAsync(
        Guid? semesterId,
        CancellationToken cancellationToken = default);

    /// <summary>Every active slot, as plain values, for conflict detection.</summary>
    Task<IReadOnlyList<ExistingScheduleSlot>> GetAllSlotsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Adds or persists a slot.</summary>
    Task<Guid> SaveScheduleAsync(ClassSchedule schedule, CancellationToken cancellationToken = default);

    Task<bool> DeleteScheduleAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ClassSchedule?> GetScheduleEntityAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Timetable rows for a teacher.</summary>
    Task<IReadOnlyList<ScheduleDto>> GetTeacherTimetableAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Timetable rows for a student's registered courses.</summary>
    Task<IReadOnlyList<ScheduleDto>> GetStudentTimetableAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);
    /// <summary>Classroom details, needed for capacity and room-type checks.</summary>
    Task<ClassroomSnapshot?> GetClassroomAsync(Guid classroomId, CancellationToken cancellationToken = default);

    /// <summary>Projects specific slot ids into display DTOs with course and room names.</summary>
    Task<IReadOnlyList<ScheduleDto>> GetSlotsAsDtosAsync(
        IReadOnlyCollection<Guid> scheduleIds,
        CancellationToken cancellationToken = default);
}

/// <summary>Room facts required by the conflict detector.</summary>
public sealed record ClassroomSnapshot(Guid Id, string Code, int Capacity, RoomType RoomType);

/// <summary>Offering summary used by the schedule form's picker.</summary>
public sealed record ScheduleOfferingOption(
    Guid Id,
    string CourseCode,
    string Title,
    string SectionCode,
    Guid TeacherId,
    string TeacherName,
    int Capacity,
    bool RequiresLabRoom);