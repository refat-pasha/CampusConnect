using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.People;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.People;

namespace CampusConnect.Application.Services.People;

public interface ITeacherService : ICrudService<TeacherDto, TeacherFormDto>
{
    Task<IReadOnlyList<TeacherDto>> GetAllAsync(CancellationToken cancellationToken = default);
}

public sealed class TeacherService : CrudServiceBase<Teacher, TeacherDto, TeacherFormDto>, ITeacherService
{
    private readonly IGenericRepository<Teacher> _teachers;

    public TeacherService(IGenericRepository<Teacher> repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork) => _teachers = repository;

    protected override string EntityName => "Teacher";

    protected override TeacherDto MapToDto(Teacher entity) => new()
    {
        Id = entity.Id,
        EmployeeNumber = entity.EmployeeNumber,
        FullName = entity.FullName,
        Email = entity.Email,
        Phone = entity.Phone,
        Designation = entity.Designation,
        Specialization = entity.Specialization,
        Qualification = entity.Qualification,
        DepartmentId = entity.DepartmentId,
        DepartmentName = entity.Department?.Name ?? string.Empty,
        MaxWeeklyLoadHours = entity.MaxWeeklyLoadHours,
        IsActive = entity.IsActive
    };

    /// <summary>
    /// Projects in SQL so the department name resolves. Read from an untracked entity it is
    /// null, leaving a blank department column in the teacher list.
    /// </summary>
    protected override IQueryable<TeacherDto> ProjectToDto(IQueryable<Teacher> query)
        => query.Select(t => new TeacherDto
        {
            Id = t.Id,
            EmployeeNumber = t.EmployeeNumber,
            FullName = t.FirstName + " " + t.LastName,
            Email = t.Email,
            Phone = t.Phone,
            Designation = t.Designation,
            Specialization = t.Specialization,
            Qualification = t.Qualification,
            DepartmentId = t.DepartmentId,
            DepartmentName = t.Department != null ? t.Department.Name : string.Empty,
            MaxWeeklyLoadHours = t.MaxWeeklyLoadHours,
            IsActive = t.IsActive,
            OfferingCount = t.Offerings.Count
        });

    protected override void MapToEntity(TeacherFormDto form, Teacher entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(TeacherFormDto form, Teacher entity, bool isNew)
    {
        entity.EmployeeNumber = form.EmployeeNumber.Trim().ToUpperInvariant();
        entity.FirstName = form.FirstName.Trim();
        entity.LastName = form.LastName.Trim();
        entity.Email = form.Email?.Trim();
        entity.Phone = form.Phone?.Trim();
        entity.Designation = form.Designation?.Trim();
        entity.Qualification = form.Qualification?.Trim();
        entity.Specialization = form.Specialization?.Trim();
        entity.OfficeLocation = form.OfficeLocation?.Trim();
        entity.MaxWeeklyLoadHours = form.MaxWeeklyLoadHours;
        entity.DepartmentId = form.DepartmentId;
        entity.IsActive = form.IsActive;
    }

    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        TeacherFormDto form,
        Teacher? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var number = form.EmployeeNumber.Trim().ToUpperInvariant();

        if (await _teachers.AnyAsync(
                x => x.EmployeeNumber == number && (existing == null || x.Id != existing.Id),
                cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_number", $"Employee number '{number}' is already assigned."));
        }

        return errors;
    }

    protected override IQueryable<Teacher> ApplyFilters(IQueryable<Teacher> query, ListQuery filter)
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
            query = query.Where(x => x.EmployeeNumber.Contains(term)
                || x.FirstName.Contains(term)
                || x.LastName.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Teacher> ApplyOrdering(IQueryable<Teacher> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.EmployeeNumber).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.EmployeeNumber).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<TeacherDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _teachers.ListAsync(
            _teachers.ListQueryable().OrderBy(x => x.EmployeeNumber),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }
}