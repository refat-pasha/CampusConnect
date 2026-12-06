using CampusConnect.Application.DTOs.Scheduling;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Repositories;

/// <summary>Schedule queries resolved as SQL projections inside the data layer.</summary>
public sealed class ScheduleRepository(AppDbContext db) : IScheduleRepository
{
    public async Task<IReadOnlyList<ScheduleOfferingOption>> GetOfferingOptionsAsync(
        Guid? semesterId,
        CancellationToken cancellationToken = default)
    {
        var query = db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.IsActive);

        if (semesterId is { } id && id != Guid.Empty)
        {
            query = query.Where(o => o.SemesterId == id);
        }

        return await query
            .OrderBy(o => o.Course.Code)
            .Select(o => new ScheduleOfferingOption(
                o.Id,
                o.Course.Code,
                o.Course.Title,
                o.SectionCode,
                o.TeacherId,
                o.Teacher.FirstName + " " + o.Teacher.LastName,
                o.Capacity,

                // A laboratory course may only be scheduled into a laboratory room.
                o.Course.IsLab))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ExistingScheduleSlot>> GetAllSlotsAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.ClassSchedules
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new ExistingScheduleSlot(
                s.Id,
                s.OfferingId,
                s.Offering.Course.Code + " Section " + s.Offering.SectionCode,
                s.DayOfWeek,
                s.StartTime,
                s.EndTime,
                s.ClassroomId,
                s.Classroom.Code,
                s.Classroom.Capacity,
                s.Offering.TeacherId,
                s.Offering.Teacher.FirstName + " " + s.Offering.Teacher.LastName))
            .ToListAsync(cancellationToken);
    }

    public async Task<ClassroomSnapshot?> GetClassroomAsync(
        Guid classroomId,
        CancellationToken cancellationToken = default)
    {
        return await db.Classrooms
            .AsNoTracking()
            .Where(c => c.Id == classroomId)
            .Select(c => new ClassroomSnapshot(c.Id, c.Code, c.Capacity, c.RoomType))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid> SaveScheduleAsync(
        ClassSchedule schedule,
        CancellationToken cancellationToken = default)
    {
        // Entity Ids are generated in the base constructor, so a brand-new schedule never has
        // an empty Id and cannot be told apart from a loaded one by inspecting the key.
        // The tracked state is the only reliable signal: detached means "not in this context yet".
        var entry = db.Entry(schedule);

        if (entry.State == EntityState.Detached)
        {
            db.ClassSchedules.Add(schedule);
        }
        else
        {
            // Only the fields this form owns; other columns (auditing, soft-delete) are untouched.
            entry.State = EntityState.Modified;
        }

        await db.SaveChangesAsync(cancellationToken);

        return schedule.Id;
    }

    public async Task<bool> DeleteScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // The soft-delete interceptor converts this Remove into an IsDeleted flag.
        var schedule = await db.ClassSchedules
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (schedule is null)
        {
            return false;
        }

        db.ClassSchedules.Remove(schedule);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    public Task<ClassSchedule?> GetScheduleEntityAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.ClassSchedules.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ScheduleDto>> GetSlotsAsDtosAsync(
        IReadOnlyCollection<Guid> scheduleIds,
        CancellationToken cancellationToken = default)
    {
        if (scheduleIds.Count == 0)
        {
            return [];
        }

        return await db.ClassSchedules
            .AsNoTracking()
            .Where(s => scheduleIds.Contains(s.Id) && s.IsActive)
            .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new ScheduleDto
            {
                Id = s.Id,
                OfferingId = s.OfferingId,
                CourseCode = s.Offering.Course.Code,
                Title = s.Offering.Course.Title,
                SectionCode = s.Offering.SectionCode,
                TeacherName = s.Offering.Teacher.FirstName + " " + s.Offering.Teacher.LastName,
                ClassroomCode = s.Classroom.Code,
                RoomType = s.RoomType.ToString(),
                DayOfWeek = s.DayOfWeek,
                StartTime = s.StartTime,
                EndTime = s.EndTime
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduleDto>> GetTeacherTimetableAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        var ids = await db.ClassSchedules
            .AsNoTracking()
            .Where(s => s.IsActive && s.Offering.TeacherId == teacherId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        return await GetSlotsAsDtosAsync(ids, cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduleDto>> GetStudentTimetableAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // Only actively registered courses, so a dropped course leaves the timetable at once.
        var ids = await db.ClassSchedules
            .AsNoTracking()
            .Where(s => s.IsActive && db.CourseRegistrations.Any(
                r => r.StudentId == studentId &&
                      r.OfferingId == s.OfferingId &&
                      r.Status == Domain.Enums.RegistrationStatus.Registered))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        return await GetSlotsAsDtosAsync(ids, cancellationToken);
    }
}