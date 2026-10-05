using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.People;
namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// An intake cohort, e.g. "2024-2028". Groups students who progress together and share a
/// registration window and graduation target.
/// </summary>
public class Batch : SoftDeletableEntity
{
    /// <summary>Human-readable cohort name, e.g. "Fall 2024".</summary>
    public string Name { get; set; } = null!;

    /// <summary>Short code used in lists, e.g. "F2024".</summary>
    public string Code { get; set; } = null!;

    public Guid ProgramId { get; set; }

    public DateOnly AdmissionDate { get; set; }

    /// <summary>Derived from program duration; used for graduation-eligibility reporting.</summary>
    public DateOnly? ExpectedGraduationDate { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public Program Program { get; set; } = null!;
    public ICollection<Student> Students { get; set; } = new List<Student>();
}