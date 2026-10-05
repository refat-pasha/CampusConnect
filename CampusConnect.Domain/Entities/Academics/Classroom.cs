using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>A physical or virtual teaching space, used for scheduling conflict detection.</summary>
public class Classroom : SoftDeletableEntity
{
    public string Code { get; set; } = null!;

    public string? Building { get; set; }

    public string RoomNumber { get; set; } = null!;

    /// <summary>Seating capacity; validated against expected section size when scheduling.</summary>
    public int Capacity { get; set; }

    public RoomType RoomType { get; set; } = RoomType.Lecture;

    public bool HasProjector { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public ICollection<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
}