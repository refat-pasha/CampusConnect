using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// A degree program offered by a department. TotalCreditsRequired drives the degree
/// progress tracker in Phase 11.
/// </summary>
public class Program : SoftDeletableEntity
{
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public ProgramLevel Level { get; set; } = ProgramLevel.Undergraduate;

    /// <summary>Number of semesters in the program, used to derive expected graduation.</summary>
    public int DurationInSemesters { get; set; }

    /// <summary>Total credits a student must earn to graduate.</summary>
    public decimal TotalCreditsRequired { get; set; }

    public Guid DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public Department Department { get; set; } = null!;
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Batch> Batches { get; set; } = new List<Batch>();
    public ICollection<ProgramCourse> Curriculum { get; set; } = new List<ProgramCourse>();
}