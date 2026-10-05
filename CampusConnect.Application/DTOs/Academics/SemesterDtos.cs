using System.ComponentModel.DataAnnotations;

namespace CampusConnect.Application.DTOs.Academics;

public class SemesterDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int AcademicYear { get; set; }
    public string Term { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly RegistrationStart { get; set; }
    public DateOnly RegistrationEnd { get; set; }
    public DateOnly DropStart { get; set; }
    public DateOnly DropEnd { get; set; }
    public DateOnly ExamStart { get; set; }
    public DateOnly ExamEnd { get; set; }
    public bool IsRegistrationOpen { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsActive { get; set; }
    public int OfferingCount { get; set; }

    /// <summary>Whether registration is open right now, given the caller's clock.</summary>
    public bool RegistrationOpenNow { get; set; }
}

public class SemesterFormDto
{
    [Required(ErrorMessage = "Semester name is required.")]
    [StringLength(50)]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Code is required.")]
    [StringLength(20, MinimumLength = 3)]
    [Display(Name = "Code")]
    public string Code { get; set; } = string.Empty;

    [Range(2000, 2200, ErrorMessage = "Academic year must be a realistic year.")]
    [Display(Name = "Academic year")]
    public int AcademicYear { get; set; }

    [Required(ErrorMessage = "Term is required.")]
    public Domain.Enums.Term Term { get; set; } = Domain.Enums.Term.Fall;

    [Required(ErrorMessage = "Start date is required.")]
    [Display(Name = "Start date")]
    public DateOnly StartDate { get; set; }

    [Required(ErrorMessage = "End date is required.")]
    [Display(Name = "End date")]
    public DateOnly EndDate { get; set; }

    [Required(ErrorMessage = "Registration start is required.")]
    [Display(Name = "Registration opens")]
    public DateOnly RegistrationStart { get; set; }

    [Required(ErrorMessage = "Registration end is required.")]
    [Display(Name = "Registration closes")]
    public DateOnly RegistrationEnd { get; set; }

    [Display(Name = "Drop opens")]
    public DateOnly DropStart { get; set; }

    [Display(Name = "Drop closes")]
    public DateOnly DropEnd { get; set; }

    [Display(Name = "Exams start")]
    public DateOnly ExamStart { get; set; }

    [Display(Name = "Exams end")]
    public DateOnly ExamEnd { get; set; }

    [Display(Name = "Force registration open")]
    public bool IsRegistrationOpen { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class ClassroomDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Building { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string RoomType { get; set; } = string.Empty;
    public bool HasProjector { get; set; }
    public bool IsActive { get; set; }
}

public class ClassroomFormDto
{
    [Required(ErrorMessage = "Room code is required.")]
    [StringLength(20, MinimumLength = 2)]
    public string Code { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Building { get; set; }

    [Required(ErrorMessage = "Room number is required.")]
    [StringLength(20)]
    [Display(Name = "Room number")]
    public string RoomNumber { get; set; } = string.Empty;

    [Range(1, 1000, ErrorMessage = "Capacity must be between 1 and 1000.")]
    public int Capacity { get; set; } = 40;

    [Required(ErrorMessage = "Room type is required.")]
    public Domain.Enums.RoomType RoomType { get; set; } = Domain.Enums.RoomType.Lecture;

    [Display(Name = "Projector")]
    public bool HasProjector { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}