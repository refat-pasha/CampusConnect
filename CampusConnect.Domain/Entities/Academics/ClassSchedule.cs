using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
namespace CampusConnect.Domain.Entities.Academics;

/// <summary>A weekly meeting pattern for a course offering (day, time, room).</summary>
public class ClassSchedule : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public Guid ClassroomId { get; set; }

    public RoomType RoomType { get; set; } = RoomType.Lecture;

    public bool IsActive { get; set; } = true;

    public CourseOffering Offering { get; set; } = null!;

    public Classroom Classroom { get; set; } = null!;

    /// <summary>Duration in minutes, used by the conflict detector.</summary>
    public int DurationMinutes => (EndTime - StartTime).TotalMinutes is var minutes && minutes > 0
        ? (int)minutes
        : 0;

    /// <summary>
    /// True when this schedule overlaps the supplied interval on the same weekday.
    /// Half-open intervals are used, so 09:00-10:00 and 10:00-11:00 do NOT conflict.
    /// </summary>
    public bool Overlaps(DayOfWeek day, TimeOnly start, TimeOnly end)
        => DayOfWeek == day && StartTime < end && start < EndTime;
}