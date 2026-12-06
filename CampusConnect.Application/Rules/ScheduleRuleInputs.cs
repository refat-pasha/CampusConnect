using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Application.Rules;

/// <summary>Schedule conflict identifiers, shared by the detector and its tests.</summary>
public static class ScheduleRuleCodes
{
    public const string TeacherBusy = "teacher_busy";
    public const string ClassroomBusy = "classroom_busy";
    public const string SectionBusy = "section_busy";
    public const string InvalidTimeRange = "invalid_time_range";
    public const string ClassroomTooSmall = "classroom_too_small";
    public const string RoomTypeMismatch = "room_type_mismatch";
    public const string TeacherUnavailable = "teacher_unavailable";
}

/// <summary>One existing weekly meeting that a new slot is being checked against.</summary>
public sealed record ExistingScheduleSlot(
    Guid ScheduleId,
    Guid OfferingId,
    string OfferingLabel,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    Guid ClassroomId,
    string ClassroomCode,
    int ClassroomCapacity,
    Guid TeacherId,
    string TeacherName);

/// <summary>Everything the detector needs about the slot being created or moved.</summary>
public sealed record ScheduleRequest(
    Guid? ExcludingScheduleId,
    Guid OfferingId,
    string CourseCode,
    string SectionCode,
    Guid TeacherId,
    string TeacherName,
    Guid ClassroomId,
    string ClassroomCode,
    int ClassroomCapacity,
    RoomType ClassroomRoomType,
    RoomType RequiredRoomType,
    int RequiredCapacity,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    IReadOnlyList<ExistingScheduleSlot> ExistingSlots);

/// <summary>Outcome of one conflict check.</summary>
public sealed class ScheduleDecision
{
    public ScheduleDecision(bool isValid, IReadOnlyList<Error> conflicts)
    {
        IsValid = isValid;
        Conflicts = conflicts;
    }

    public bool IsValid { get; }

    public IReadOnlyList<Error> Conflicts { get; }

    public string DecisionSummary => IsValid
        ? "No conflicts. The slot is available."
        : $"Blocked by {Conflicts.Count} conflict(s).";
}