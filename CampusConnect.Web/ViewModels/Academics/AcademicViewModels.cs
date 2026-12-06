using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Web.ViewModels.Academics;

/// <summary>
/// A single option in a dependent dropdown (department → program → batch).
/// <see cref="ParentId"/> is what lets the client filter one list by the choice made in
/// another, so a student form cannot pair a program with a department it does not belong to.
/// </summary>
public sealed record SelectOption(Guid Value, string Text, Guid? ParentId = null);

/// <summary>Option lists shared by the create/edit forms.</summary>
public sealed class AcademicLookups
{
    public IReadOnlyList<SelectOption> Departments { get; init; } = [];

    public IReadOnlyList<SelectOption> Programs { get; init; } = [];

    public IReadOnlyList<SelectOption> Batches { get; init; } = [];
}

public class CourseListViewModel : ListViewModelBase
{
    public IReadOnlyList<CourseDto> Items { get; init; } = [];

    public Guid? DepartmentId { get; init; }

    public IReadOnlyList<SelectOption> Departments { get; init; } = [];
}

public class CourseFormViewModel
{
    public Guid? Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal CreditHours { get; set; } = 3m;

    public int ContactHours { get; set; } = 3;

    public int Level { get; set; } = 100;

    public CourseType CourseType { get; set; } = CourseType.Core;

    public Guid DepartmentId { get; set; }

    public bool IsLab { get; set; }

    public bool IsActive { get; set; } = true;

    public IReadOnlyList<SelectOption> Departments { get; set; } = [];

    public CourseFormDto ToFormDto() => new()
    {
        Code = Code,
        Title = Title,
        Description = Description,
        CreditHours = CreditHours,
        ContactHours = ContactHours,
        Level = Level,
        CourseType = CourseType,
        DepartmentId = DepartmentId,
        IsLab = IsLab,
        IsActive = IsActive
    };
}

public class ProgramListViewModel : ListViewModelBase
{
    public IReadOnlyList<ProgramDto> Items { get; init; } = [];

    public Guid? DepartmentId { get; init; }

    public IReadOnlyList<SelectOption> Departments { get; init; } = [];
}

public class ProgramFormViewModel
{
    public Guid? Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public ProgramLevel Level { get; set; } = ProgramLevel.Undergraduate;

    public int DurationInSemesters { get; set; } = 8;

    public decimal TotalCreditsRequired { get; set; } = 120m;

    public Guid DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    public IReadOnlyList<SelectOption> Departments { get; set; } = [];

    public ProgramFormDto ToFormDto() => new()
    {
        Code = Code,
        Name = Name,
        Description = Description,
        Level = Level,
        DurationInSemesters = DurationInSemesters,
        TotalCreditsRequired = TotalCreditsRequired,
        DepartmentId = DepartmentId,
        IsActive = IsActive
    };
}

public class SemesterListViewModel : ListViewModelBase
{
    public IReadOnlyList<SemesterDto> Items { get; init; } = [];
}

public class SemesterFormViewModel
{
    public Guid? Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public int AcademicYear { get; set; } = DateTime.UtcNow.Year;

    public Term Term { get; set; } = Term.Fall;

    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public DateOnly EndDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(4));

    public DateOnly RegistrationStart { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public DateOnly RegistrationEnd { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));

    public DateOnly DropStart { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));

    public DateOnly DropEnd { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(28));

    public DateOnly ExamStart { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3));

    public DateOnly ExamEnd { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(4));

    public bool IsRegistrationOpen { get; set; }

    public bool IsActive { get; set; } = true;

    public SemesterFormDto ToFormDto() => new()
    {
        Name = Name,
        Code = Code,
        AcademicYear = AcademicYear,
        Term = Term,
        StartDate = StartDate,
        EndDate = EndDate,
        RegistrationStart = RegistrationStart,
        RegistrationEnd = RegistrationEnd,
        DropStart = DropStart,
        DropEnd = DropEnd,
        ExamStart = ExamStart,
        ExamEnd = ExamEnd,
        IsRegistrationOpen = IsRegistrationOpen,
        IsActive = IsActive
    };
}

public class ClassroomListViewModel : ListViewModelBase
{
    public IReadOnlyList<ClassroomDto> Items { get; init; } = [];
}

public class ClassroomFormViewModel
{
    public Guid? Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string? Building { get; set; }

    public string RoomNumber { get; set; } = string.Empty;

    public int Capacity { get; set; } = 40;

    public RoomType RoomType { get; set; } = RoomType.Lecture;

    public bool HasProjector { get; set; }

    public bool IsActive { get; set; } = true;

    public ClassroomFormDto ToFormDto() => new()
    {
        Code = Code,
        Building = Building,
        RoomNumber = RoomNumber,
        Capacity = Capacity,
        RoomType = RoomType,
        HasProjector = HasProjector,
        IsActive = IsActive
    };
}
