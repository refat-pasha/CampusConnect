using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// A catalog course. Prerequisites and curriculum membership hang off this entity, which
/// makes it the reference point for the registration rule engine in Phase 4.
/// </summary>
public class Course : SoftDeletableEntity
{
    /// <summary>Unique catalog code, e.g. "CSE101".</summary>
    public string Code { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Credit weight. decimal(3,2) so half-credit courses are representable.</summary>
    public decimal CreditHours { get; set; }

    /// <summary>Scheduled teaching hours per week.</summary>
    public int ContactHours { get; set; }

    /// <summary>Academic level: 100 = year one, 400 = final year.</summary>
    public int Level { get; set; }

    public CourseType CourseType { get; set; } = CourseType.Core;

    public Guid DepartmentId { get; set; }

    public bool IsLab { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public Department Department { get; set; } = null!;

    public ICollection<CourseOffering> Offerings { get; set; } = new List<CourseOffering>();

    /// <summary>Courses that must be completed before taking this one.</summary>
    public ICollection<CoursePrerequisite> Prerequisites { get; set; } = new List<CoursePrerequisite>();

    /// <summary>Courses that list this one as a prerequisite.</summary>
    public ICollection<CoursePrerequisite> PrerequisiteOf { get; set; } = new List<CoursePrerequisite>();

    public ICollection<ProgramCourse> Programs { get; set; } = new List<ProgramCourse>();
}