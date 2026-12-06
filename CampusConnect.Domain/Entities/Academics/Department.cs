using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.People;
namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// An academic department. The root of the academic hierarchy: it owns programs, teachers
/// and courses, and scopes DepartmentAdmin access.
/// </summary>
public class Department : SoftDeletableEntity
{
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Faculty or institute the department belongs to.</summary>
    public string? FacultyName { get; set; }

    /// <summary>Head of department. Set once Teacher records exist.</summary>
    public Guid? HeadOfDepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public ICollection<Program> Programs { get; set; } = new List<Program>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<Teacher> Teachers { get; set; } = new List<Teacher>();
    public ICollection<Student> Students { get; set; } = new List<Student>();
}