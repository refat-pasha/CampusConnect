using System.ComponentModel.DataAnnotations;

namespace CampusConnect.Application.DTOs.People;

public class StudentDto
{
    public Guid Id { get; set; }
    public string StudentNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string Gender { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public Guid BatchId { get; set; }
    public string BatchName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal? CurrentCgpa { get; set; }
    public decimal CreditsEarned { get; set; }
    public DateOnly AdmissionDate { get; set; }
    public bool IsActive { get; set; }
}

public class StudentFormDto
{
    [Required(ErrorMessage = "Student number is required.")]
    [StringLength(20, MinimumLength = 3)]
    [Display(Name = "Student number")]
    public string StudentNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(100)]
    [Display(Name = "First name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(100)]
    [Display(Name = "Last name")]
    public string LastName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string? Email { get; set; }

    [Phone]
    [StringLength(20)]
    public string? Phone { get; set; }

    [Display(Name = "Date of birth")]
    public DateOnly? DateOfBirth { get; set; }

    public Domain.Enums.Gender Gender { get; set; } = Domain.Enums.Gender.Unspecified;

    [StringLength(60)]
    public string? Nationality { get; set; }

    [StringLength(10)]
    [Display(Name = "Blood group")]
    public string? BloodGroup { get; set; }

    [StringLength(400)]
    [Display(Name = "Address")]
    public string? PermanentAddress { get; set; }

    [StringLength(150)]
    [Display(Name = "Guardian name")]
    public string? GuardianName { get; set; }

    [Phone]
    [StringLength(20)]
    [Display(Name = "Guardian phone")]
    public string? GuardianPhone { get; set; }

    [Required(ErrorMessage = "Department is required.")]
    public Guid DepartmentId { get; set; }

    [Required(ErrorMessage = "Program is required.")]
    public Guid ProgramId { get; set; }

    [Required(ErrorMessage = "Batch is required.")]
    public Guid BatchId { get; set; }

    [Required(ErrorMessage = "Admission date is required.")]
    [Display(Name = "Admission date")]
    public DateOnly AdmissionDate { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class TeacherDto
{
    public Guid Id { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Designation { get; set; }
    public string? Specialization { get; set; }
    public string? Qualification { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public decimal MaxWeeklyLoadHours { get; set; }
    public bool IsActive { get; set; }
    public int OfferingCount { get; set; }
}

public class TeacherFormDto
{
    [Required(ErrorMessage = "Employee number is required.")]
    [StringLength(20, MinimumLength = 2)]
    [Display(Name = "Employee number")]
    public string EmployeeNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(100)]
    [Display(Name = "First name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(100)]
    [Display(Name = "Last name")]
    public string LastName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string? Email { get; set; }

    [Phone]
    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(80)]
    public string? Designation { get; set; }

    [StringLength(150)]
    public string? Qualification { get; set; }

    [StringLength(200)]
    public string? Specialization { get; set; }

    [StringLength(120)]
    [Display(Name = "Office")]
    public string? OfficeLocation { get; set; }

    [Range(0, 40, ErrorMessage = "Maximum weekly load must be between 0 and 40 hours.")]
    [Display(Name = "Max weekly load (hours)")]
    public decimal MaxWeeklyLoadHours { get; set; } = 12m;

    [Required(ErrorMessage = "Department is required.")]
    public Guid DepartmentId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}