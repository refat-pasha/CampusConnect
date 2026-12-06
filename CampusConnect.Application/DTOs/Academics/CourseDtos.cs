using System.ComponentModel.DataAnnotations;

namespace CampusConnect.Application.DTOs.Academics;

public class CourseDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal CreditHours { get; set; }
    public int ContactHours { get; set; }
    public int Level { get; set; }
    public string CourseType { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public bool IsLab { get; set; }
    public bool IsActive { get; set; }
    public int PrerequisiteCount { get; set; }
    public int OfferingCount { get; set; }
}

public class CourseFormDto
{
    [Required(ErrorMessage = "Course code is required.")]
    [StringLength(20, MinimumLength = 3)]
    [RegularExpression("^[A-Za-z]{2,6}[0-9]{3,4}$",
        ErrorMessage = "Use a code such as CSE101 (2-6 letters followed by 3-4 digits).")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Course title is required.")]
    [StringLength(200)]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Range(0.5, 12, ErrorMessage = "Credits must be between 0.5 and 12.")]
    [Display(Name = "Credit hours")]
    public decimal CreditHours { get; set; } = 3m;

    [Range(0, 40, ErrorMessage = "Contact hours must be between 0 and 40.")]
    [Display(Name = "Contact hours")]
    public int ContactHours { get; set; } = 3;

    [Range(100, 800, ErrorMessage = "Level must be a multiple of 100 between 100 and 800.")]
    [Display(Name = "Level")]
    public int Level { get; set; } = 100;

    [Required(ErrorMessage = "Course type is required.")]
    public Domain.Enums.CourseType CourseType { get; set; } = Domain.Enums.CourseType.Core;

    [Required(ErrorMessage = "Department is required.")]
    public Guid DepartmentId { get; set; }

    [Display(Name = "Laboratory")]
    public bool IsLab { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}