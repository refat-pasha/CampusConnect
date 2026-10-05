using System.ComponentModel.DataAnnotations;

namespace CampusConnect.Application.DTOs.Academics;

public class DepartmentDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? FacultyName { get; set; }
    public Guid? HeadOfDepartmentId { get; set; }
    public string? HeadOfDepartmentName { get; set; }
    public bool IsActive { get; set; }
    public int ProgramCount { get; set; }
    public int CourseCount { get; set; }
    public int TeacherCount { get; set; }
}

public class DepartmentFormDto
{
    [Required(ErrorMessage = "Department code is required.")]
    [StringLength(20, MinimumLength = 2)]
    [RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "Code may contain letters, numbers and hyphens only.")]
    [Display(Name = "Code")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department name is required.")]
    [StringLength(150)]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(150)]
    [Display(Name = "Faculty")]
    public string? FacultyName { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class ProgramDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Level { get; set; } = string.Empty;
    public int DurationInSemesters { get; set; }
    public decimal TotalCreditsRequired { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int StudentCount { get; set; }
    public int CourseCount { get; set; }
}

public class ProgramFormDto
{
    [Required(ErrorMessage = "Program code is required.")]
    [StringLength(20, MinimumLength = 2)]
    [RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "Code may contain letters, numbers and hyphens only.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Program name is required.")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Level is required.")]
    public Domain.Enums.ProgramLevel Level { get; set; } = Domain.Enums.ProgramLevel.Undergraduate;

    [Range(1, 24, ErrorMessage = "Duration must be between 1 and 24 semesters.")]
    [Display(Name = "Duration (semesters)")]
    public int DurationInSemesters { get; set; } = 8;

    [Range(1, 400, ErrorMessage = "Required credits must be between 1 and 400.")]
    [Display(Name = "Total credits required")]
    public decimal TotalCreditsRequired { get; set; } = 120m;

    [Required(ErrorMessage = "Department is required.")]
    public Guid DepartmentId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}