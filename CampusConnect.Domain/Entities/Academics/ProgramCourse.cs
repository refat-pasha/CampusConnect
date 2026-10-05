using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// Curriculum entry: places a course in a program at a specific semester. This table is
/// what makes the degree progress tracker possible in Phase 11.
/// </summary>
public class ProgramCourse
{
    public Guid Id { get; set; }

    public Guid ProgramId { get; set; }

    public Guid CourseId { get; set; }

    /// <summary>Semester number in which the course is normally taken (1-based).</summary>
    public int SemesterNumber { get; set; }

    public CourseCategory Category { get; set; } = CourseCategory.Mandatory;

    public Program Program { get; set; } = null!;

    public Course Course { get; set; } = null!;
}