using CampusConnect.Application.DTOs.People;
using CampusConnect.Domain.Enums;
using CampusConnect.Web.ViewModels.Academics;

namespace CampusConnect.Web.ViewModels.People;

public class StudentListViewModel : ListViewModelBase
{
    public IReadOnlyList<StudentDto> Items { get; init; } = [];

    public Guid? DepartmentId { get; init; }

    public IReadOnlyList<SelectOption> Departments { get; init; } = [];
}

public class StudentFormViewModel
{
    public Guid? Id { get; set; }

    public string StudentNumber { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public Gender Gender { get; set; } = Gender.Unspecified;

    public string? Nationality { get; set; }

    public string? BloodGroup { get; set; }

    public string? PermanentAddress { get; set; }

    public string? GuardianName { get; set; }

    public string? GuardianPhone { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid ProgramId { get; set; }

    public Guid BatchId { get; set; }

    public DateOnly AdmissionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public bool IsActive { get; set; } = true;

    public AcademicLookups Lookups { get; set; } = new();

    public StudentFormDto ToFormDto() => new()
    {
        StudentNumber = StudentNumber,
        FirstName = FirstName,
        LastName = LastName,
        Email = Email,
        Phone = Phone,
        DateOfBirth = DateOfBirth,
        Gender = Gender,
        Nationality = Nationality,
        BloodGroup = BloodGroup,
        PermanentAddress = PermanentAddress,
        GuardianName = GuardianName,
        GuardianPhone = GuardianPhone,
        DepartmentId = DepartmentId,
        ProgramId = ProgramId,
        BatchId = BatchId,
        AdmissionDate = AdmissionDate,
        IsActive = IsActive
    };
}

public class TeacherListViewModel : ListViewModelBase
{
    public IReadOnlyList<TeacherDto> Items { get; init; } = [];

    public Guid? DepartmentId { get; init; }

    public IReadOnlyList<SelectOption> Departments { get; init; } = [];
}

public class TeacherFormViewModel
{
    public Guid? Id { get; set; }

    public string EmployeeNumber { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Designation { get; set; }

    public string? Qualification { get; set; }

    public string? Specialization { get; set; }

    public string? OfficeLocation { get; set; }

    public decimal MaxWeeklyLoadHours { get; set; } = 12m;

    public Guid DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    public IReadOnlyList<SelectOption> Departments { get; set; } = [];

    public TeacherFormDto ToFormDto() => new()
    {
        EmployeeNumber = EmployeeNumber,
        FirstName = FirstName,
        LastName = LastName,
        Email = Email,
        Phone = Phone,
        Designation = Designation,
        Qualification = Qualification,
        Specialization = Specialization,
        OfficeLocation = OfficeLocation,
        MaxWeeklyLoadHours = MaxWeeklyLoadHours,
        DepartmentId = DepartmentId,
        IsActive = IsActive
    };
}
