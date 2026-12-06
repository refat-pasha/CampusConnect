using CampusConnect.Domain.Common;
namespace CampusConnect.Domain.Entities.People;

/// <summary>A teaching staff member and their workload constraints.</summary>
public class Teacher : SoftDeletableEntity
{
    /// <summary>Employee number, unique across the institution.</summary>
    public string EmployeeNumber { get; set; } = null!;

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Designation { get; set; }

    public string? Qualification { get; set; }

    public string? Specialization { get; set; }

    public DateOnly? JoiningDate { get; set; }

    public string? OfficeLocation { get; set; }

    public string? ProfileImagePath { get; set; }

    /// <summary>
    /// Weekly teaching-hour ceiling used by the Phase 5 workload report, so a teacher
    /// cannot be overloaded by an unnoticed scheduling mistake.
    /// </summary>
    public decimal MaxWeeklyLoadHours { get; set; } = 12m;

    public Guid DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public Academics.Department Department { get; set; } = null!;

    public Academics.Department? HeadedDepartment { get; set; }

    public ICollection<Academics.CourseOffering> Offerings { get; set; } = new List<Academics.CourseOffering>();

    public string FullName => $"{FirstName} {LastName}".Trim();
}