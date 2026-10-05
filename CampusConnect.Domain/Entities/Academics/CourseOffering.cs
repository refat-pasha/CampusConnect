using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// A course scheduled in a specific semester and section, taught by one teacher.
/// Students register for an offering, not for a course, which is what allows the same
/// course to run twice with different teachers in the same term.
/// </summary>
public class CourseOffering : SoftDeletableEntity
{
    public Guid CourseId { get; set; }

    public Guid SemesterId { get; set; }

    public Guid TeacherId { get; set; }

    /// <summary>Section label, e.g. "A" or "B". Unique within a semester/course.</summary>
    public string SectionCode { get; set; } = null!;

    public int Capacity { get; set; }

    /// <summary>
    /// Maintained by the registration service. Stored so capacity checks are a single
    /// comparison instead of a COUNT query on every registration attempt.
    /// </summary>
    public int EnrolledCount { get; set; }

    public DeliveryMode DeliveryMode { get; set; } = DeliveryMode.InPerson;

    public OfferingStatus Status { get; set; } = OfferingStatus.Planned;

    public bool IsActive { get; set; } = true;

    public Course Course { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public People.Teacher Teacher { get; set; } = null!;

    public ICollection<Enrollment.CourseRegistration> Registrations { get; set; } =
        new List<Enrollment.CourseRegistration>();

    public ICollection<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();

    /// <summary>Offers left in the section. Never negative, even if capacity data drifts.</summary>
    public int SeatsRemaining => Math.Max(0, Capacity - EnrolledCount);

    /// <summary>True when a new student can be seated. A cancelled offering is never open.</summary>
    public bool HasSeats => SeatsRemaining > 0 && Status != OfferingStatus.Cancelled;

    /// <summary>True when the offering is accepting registrations at all.</summary>
    public bool IsOpenForRegistration => IsActive && Status is OfferingStatus.Planned or OfferingStatus.Ongoing;
}

public enum DeliveryMode
{
    InPerson = 1,
    Online = 2,
    Hybrid = 3
}

public enum OfferingStatus
{
    Planned = 1,
    Ongoing = 2,
    Completed = 3,
    Cancelled = 4
}