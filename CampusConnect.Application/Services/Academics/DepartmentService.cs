using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

public interface IDepartmentService : ICrudService<DepartmentDto, DepartmentFormDto>
{
    /// <summary>Lightweight list for dropdowns, ordered by name.</summary>
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken cancellationToken = default);
}

public sealed class DepartmentService(
    IGenericRepository<Department> repository,
    IUnitOfWork unitOfWork) : CrudServiceBase<Department, DepartmentDto, DepartmentFormDto>(
        repository, unitOfWork), IDepartmentService
{
    protected override string EntityName => "Department";

    protected override DepartmentDto MapToDto(Department entity) => new()
    {
        Id = entity.Id,
        Code = entity.Code,
        Name = entity.Name,
        Description = entity.Description,
        FacultyName = entity.FacultyName,
        HeadOfDepartmentId = entity.HeadOfDepartmentId,
        IsActive = entity.IsActive,
        ProgramCount = entity.Programs.Count(p => !p.IsDeleted),
        CourseCount = entity.Courses.Count(c => !c.IsDeleted),
        TeacherCount = entity.Teachers.Count(t => !t.IsDeleted)
    };

    /// <summary>
    /// Projects in SQL so the program/course/teacher counts are real.
    /// <para>
    /// Reading <c>entity.Programs.Count</c> from an untracked, non-Included entity yields 0
    /// every time — the collection is simply empty in memory. The counts therefore have to be
    /// translated to correlated subqueries by EF, which is what this projection does.
    /// </para>
    /// </summary>
    protected override IQueryable<DepartmentDto> ProjectToDto(IQueryable<Department> query)
        => query.Select(d => new DepartmentDto
        {
            Id = d.Id,
            Code = d.Code,
            Name = d.Name,
            Description = d.Description,
            FacultyName = d.FacultyName,
            HeadOfDepartmentId = d.HeadOfDepartmentId,
            IsActive = d.IsActive,
            ProgramCount = d.Programs.Count(p => !p.IsDeleted),
            CourseCount = d.Courses.Count(c => !c.IsDeleted),
            TeacherCount = d.Teachers.Count(t => !t.IsDeleted)
        });

    protected override void MapToEntity(DepartmentFormDto form, Department entity) =>
        MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(DepartmentFormDto form, Department entity, bool isNew)
    {
        entity.Code = form.Code.Trim().ToUpperInvariant();
        entity.Name = form.Name.Trim();
        entity.Description = form.Description?.Trim();
        entity.FacultyName = form.FacultyName?.Trim();
        entity.IsActive = form.IsActive;
    }

    /// <summary>
    /// Rejects a duplicate code. The unique index is the real guarantee; this check exists
    /// to return a friendly message instead of a database exception.
    /// </summary>
    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        DepartmentFormDto form,
        Department? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();

        var code = form.Code.Trim().ToUpperInvariant();

        var duplicate = await Repository.AnyAsync(
            x => x.Code == code && (existing == null || x.Id != existing.Id),
            cancellationToken);

        if (duplicate)
        {
            errors.Add(Error.Conflict(
                "duplicate_code", $"A department with code '{code}' already exists."));
        }

        return errors;
    }

    protected override IQueryable<Department> ApplyFilters(IQueryable<Department> query, ListQuery filter)
    {
        if (filter.ActiveOnly)
        {
            query = query.Where(x => x.IsActive);
        }

        if (filter.DepartmentId is { } departmentId && departmentId != Guid.Empty)
        {
            query = query.Where(x => x.Id == departmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Parameterised EF translation: the value never becomes part of the SQL text,
            // so the query is not injectable regardless of input.
            var term = filter.Search.Trim();
            query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Department> ApplyOrdering(IQueryable<Department> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.Name).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await Repository.ListAsync(
            Repository.ListQueryable().Where(x => x.IsActive).OrderBy(x => x.Name),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }
}