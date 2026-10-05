using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.People;

/// <summary>
/// A student record. Deliberately separate from the Identity login record: academic data
/// must survive account deletion, password resets and email changes.
/// </summary>
public class Student : SoftDeletableEntity
{
    /// <summary>Admission number, unique across the institution.</summary>
    public string StudentNumber { get; set; } = null!;

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public Gender Gender { get; set; } = Gender.Unspecified;

    public string? Nationality { get; set; }

    public string? BloodGroup { get; set; }

    public string? PermanentAddress { get; set; }

    public string? GuardianName { get; set; }

    public string? GuardianPhone { get; set; }

    public string? ProfileImagePath { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid ProgramId { get; set; }

    public Guid BatchId { get; set; }

    public DateOnly AdmissionDate { get; set; }

    /// <summary>Academic standing; read by the registration rule engine.</summary>
    public StudentStatus Status { get; set; } = StudentStatus.Active;

    /// <summary>
    /// Cached cumulative CGPA for dashboard speed. Recomputed from published results on
    /// publication, never trusted as the source of truth.
    /// </summary>
    public decimal? CurrentCgpa { get; set; }

    /// <summary>Cached earned credits. Source of truth remains published results.</summary>
    public decimal CreditsEarned { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public Academics.Department Department { get; set; } = null!;

    public Academics.Program Program { get; set; } = null!;

    public Academics.Batch Batch { get; set; } = null!;

    /// <summary>Full name, used in lists and dropdowns.</summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}