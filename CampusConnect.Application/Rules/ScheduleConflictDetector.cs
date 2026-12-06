using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Application.Rules;

/// <summary>
/// Detects scheduling conflicts before a class slot is saved.
/// </summary>
/// <remarks>
/// Pure and deterministic: every existing meeting is supplied as a plain value, so the
/// overlap logic is unit-testable without a database or a clock.
/// <para>
/// Overlap uses half-open intervals, so 09:00–10:00 and 10:00–11:00 do **not** conflict.
/// That is the difference between a usable timetable and one where every consecutive class
/// is flagged.
/// </para>
/// </remarks>
public static class ScheduleConflictDetector
{
    public static ScheduleDecision Evaluate(ScheduleRequest request)
    {
        var conflicts = new List<Error>();

        // ---- Time sanity -------------------------------------------------
        if (request.EndTime <= request.StartTime)
        {
            conflicts.Add(Error.Validation(
                ScheduleRuleCodes.InvalidTimeRange,
                $"The class must end after it starts ({request.StartTime:HH\\:mm}–{request.EndTime:HH\\:mm})."));

            // Overlap maths is meaningless once the range is invalid.
            return new ScheduleDecision(false, conflicts);
        }

        // Only meetings on the same weekday can possibly clash.
        var sameDay = request.ExistingSlots
            .Where(s => s.DayOfWeek == request.DayOfWeek)
            .ToList();

        foreach (var slot in sameDay)
        {
            if (!Overlaps(request.StartTime, request.EndTime, slot.StartTime, slot.EndTime))
            {
                continue;
            }

            // Editing a slot must not conflict with itself.
            if (request.ExcludingScheduleId is { } excludeId && slot.ScheduleId == excludeId)
            {
                continue;
            }

            // A teacher cannot be in two rooms at once.
            if (slot.TeacherId == request.TeacherId)
            {
                conflicts.Add(Error.Conflict(
                    ScheduleRuleCodes.TeacherBusy,
                    $"{request.TeacherName} already teaches {slot.OfferingLabel} " +
                    $"({slot.DayOfWeek} {slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm})."));
            }

            // A room cannot host two classes at once.
            if (slot.ClassroomId == request.ClassroomId)
            {
                conflicts.Add(Error.Conflict(
                    ScheduleRuleCodes.ClassroomBusy,
                    $"Room {slot.ClassroomCode} is already booked for {slot.OfferingLabel} " +
                    $"({slot.DayOfWeek} {slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm})."));
            }

            // Two sections of the same course cannot overlap: their students are the same
            // people, and one person cannot attend two rooms simultaneously.
            if (slot.OfferingId == request.OfferingId)
            {
                conflicts.Add(Error.Conflict(
                    ScheduleRuleCodes.SectionBusy,
                    $"Section {request.SectionCode} already meets as {slot.OfferingLabel} " +
                    $"({slot.DayOfWeek} {slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm})."));
            }
        }

        AddResourceChecks(request, conflicts);

        return new ScheduleDecision(conflicts.Count == 0, conflicts);
    }

    /// <summary>
    /// Resource checks that do not depend on other schedules: the room must be big enough
    /// and of a suitable type for the class.
    /// </summary>
    private static void AddResourceChecks(ScheduleRequest request, List<Error> conflicts)
    {
        if (request.ClassroomCapacity < request.RequiredCapacity)
        {
            conflicts.Add(Error.Validation(
                ScheduleRuleCodes.ClassroomTooSmall,
                $"Room {request.ClassroomCode} seats {request.ClassroomCapacity}, " +
                $"but this section expects {request.RequiredCapacity}."));
        }

        // A laboratory course needs a laboratory. Anything else may use any room.
        var needsLab = request.RequiredRoomType is RoomType.Lab or RoomType.Auditorium or RoomType.Hall;

        if (needsLab && request.ClassroomRoomType != request.RequiredRoomType)
        {
            conflicts.Add(Error.Validation(
                ScheduleRuleCodes.RoomTypeMismatch,
                $"{request.CourseCode} requires a {request.RequiredRoomType} room, " +
                $"but {request.ClassroomCode} is a {request.ClassroomRoomType} room."));
        }
    }

    /// <summary>
    /// Half-open overlap test: [aStart, aEnd) against [bStart, bEnd).
    /// </summary>
    internal static bool Overlaps(TimeOnly aStart, TimeOnly aEnd, TimeOnly bStart, TimeOnly bEnd)
        => aStart < bEnd && bStart < aEnd;
}