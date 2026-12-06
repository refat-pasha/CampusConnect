using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.People;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.People;

namespace CampusConnect.Application.Services.People;

public interface IStudentService : ICrudService<StudentDto, StudentFormDto>
{
    Task<IReadOnlyList<StudentDto>> GetAllAsync(CancellationToken cancellationToken = default);
}

public sealed class StudentService : CrudServiceBase<Student, StudentDto, StudentFormDto>, IStudentService
{
    private readonly IGenericRepository<Student> _students;

    public StudentService(IGenericRepository<Student> repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork) => _students = repository;

    protected override string EntityName => "Student";

    protected override StudentDto MapToDto(Student entity) => new()
    {
        Id = entity.Id,
        StudentNumber = entity.StudentNumber,
        FullName = entity.FullName,
        Email = entity.Email,
        Phone = entity.Phone,
        Gender = entity.Gender.ToString(),
        DepartmentId = entity.DepartmentId,
        DepartmentName = entity.Department?.Name ?? string.Empty,
        ProgramId = entity.ProgramId,
        ProgramName = entity.Program?.Name ?? string.Empty,
        BatchId = entity.BatchId,
        BatchName = entity.Batch?.Name ?? string.Empty,
        Status = entity.Status.ToString(),
        CurrentCgpa = entity.CurrentCgpa,
        CreditsEarned = entity.CreditsEarned,
        AdmissionDate = entity.AdmissionDate,
        IsActive = entity.IsActive
    };

    /// <summary>
    /// Projects in SQL so the department, program and batch names resolve. Read from an
    /// untracked entity they are null, leaving three blank columns in the student list.
    /// </summary>
    protected override IQueryable<StudentDto> ProjectToDto(IQueryable<Student> query)
        => query.Select(s => new StudentDto
        {
            Id = s.Id,
            StudentNumber = s.StudentNumber,
            FullName = s.FirstName + " " + s.LastName,
            Email = s.Email,
            Phone = s.Phone,
            Gender = s.Gender.ToString(),
            DepartmentId = s.DepartmentId,
            DepartmentName = s.Department != null ? s.Department.Name : string.Empty,
            ProgramId = s.ProgramId,
            ProgramName = s.Program != null ? s.Program.Name : string.Empty,
            BatchId = s.BatchId,
            BatchName = s.Batch != null ? s.Batch.Name : string.Empty,
            Status = s.Status.ToString(),
            CurrentCgpa = s.CurrentCgpa,
            CreditsEarned = s.CreditsEarned,
            AdmissionDate = s.AdmissionDate,
            IsActive = s.IsActive
        });

    protected override void MapToEntity(StudentFormDto form, Student entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(StudentFormDto form, Student entity, bool isNew)
    {
        entity.StudentNumber = form.StudentNumber.Trim().ToUpperInvariant();
        entity.FirstName = form.FirstName.Trim();
        entity.LastName = form.LastName.Trim();
        entity.Email = form.Email?.Trim();
        entity.Phone = form.Phone?.Trim();
        entity.DateOfBirth = form.DateOfBirth;
        entity.Gender = form.Gender;
        entity.Nationality = form.Nationality?.Trim();
        entity.BloodGroup = form.BloodGroup?.Trim();
        entity.PermanentAddress = form.PermanentAddress?.Trim();
        entity.GuardianName = form.GuardianName?.Trim();
        entity.GuardianPhone = form.GuardianPhone?.Trim();
        entity.DepartmentId = form.DepartmentId;
        entity.ProgramId = form.ProgramId;
        entity.BatchId = form.BatchId;
        entity.AdmissionDate = form.AdmissionDate;
        entity.IsActive = form.IsActive;
    }

    /// <summary>
    /// Validates the admission number plus the department/program/batch consistency that
    /// would otherwise only surface as a confusing mismatch on the dashboard.
    /// </summary>
    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        StudentFormDto form,
        Student? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var number = form.StudentNumber.Trim().ToUpperInvariant();

        if (await _students.AnyAsync(
                x => x.StudentNumber == number && (existing == null || x.Id != existing.Id),
                cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_number", $"Student number '{number}' is already assigned."));
        }

        return errors;
    }

    protected override IQueryable<Student> ApplyFilters(IQueryable<Student> query, ListQuery filter)
    {
        if (filter.ActiveOnly)
        {
            query = query.Where(x => x.IsActive);
        }

        if (filter.DepartmentId is { } departmentId && departmentId != Guid.Empty)
        {
            query = query.Where(x => x.DepartmentId == departmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(x => x.StudentNumber.Contains(term)
                || x.FirstName.Contains(term)
                || x.LastName.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Student> ApplyOrdering(IQueryable<Student> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.StudentNumber).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.StudentNumber).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<StudentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _students.ListAsync(
            _students.ListQueryable().OrderBy(x => x.StudentNumber),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }
}