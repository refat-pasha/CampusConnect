namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// Self-referencing join: a course may require one or more other courses.
/// MinimumGradePoint lets a program demand a C rather than merely "completed".
/// </summary>
public class CoursePrerequisite
{
    public Guid Id { get; set; }

    /// <summary>The course being gated.</summary>
    public Guid CourseId { get; set; }

    /// <summary>The course that must be completed first.</summary>
    public Guid PrerequisiteCourseId { get; set; }

    /// <summary>Minimum grade point required in the prerequisite, e.g. 2.00 for a C.</summary>
    public decimal MinimumGradePoint { get; set; }

    /// <summary>When true, a D grade is insufficient even though the course was passed.</summary>
    public bool MinimumGradeRequired { get; set; } = true;

    public Course Course { get; set; } = null!;

    public Course PrerequisiteCourse { get; set; } = null!;
}