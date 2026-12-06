using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

public interface ICourseService : ICrudService<CourseDto, CourseFormDto>
{
    Task<IReadOnlyList<CourseDto>> GetAllAsync(CancellationToken cancellationToken = default);
}

public sealed class CourseService : CrudServiceBase<Course, CourseDto, CourseFormDto>, ICourseService
{
    private readonly IGenericRepository<Course> _courses;

    public CourseService(IGenericRepository<Course> repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork) => _courses = repository;

    protected override string EntityName => "Course";

    protected override CourseDto MapToDto(Course entity) => new()
    {
        Id = entity.Id,
        Code = entity.Code,
        Title = entity.Title,
        Description = entity.Description,
        CreditHours = entity.CreditHours,
        ContactHours = entity.ContactHours,
        Level = entity.Level,
        CourseType = entity.CourseType.ToString(),
        DepartmentId = entity.DepartmentId,
        DepartmentName = entity.Department?.Name ?? string.Empty,
        IsLab = entity.IsLab,
        IsActive = entity.IsActive,
        PrerequisiteCount = entity.Prerequisites.Count
    };

    protected override IQueryable<CourseDto> ProjectToDto(IQueryable<Course> query)
        => query.Select(c => new CourseDto
        {
            Id = c.Id,
            Code = c.Code,
            Title = c.Title,
            Description = c.Description,
            CreditHours = c.CreditHours,
            ContactHours = c.ContactHours,
            Level = c.Level,
            CourseType = c.CourseType.ToString(),
            DepartmentId = c.DepartmentId,
            DepartmentName = c.Department != null ? c.Department.Name : string.Empty,
            IsLab = c.IsLab,
            IsActive = c.IsActive,
            PrerequisiteCount = c.Prerequisites.Count,
            OfferingCount = c.Offerings.Count
        });

    protected override void MapToEntity(CourseFormDto form, Course entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(CourseFormDto form, Course entity, bool isNew)
    {
        entity.Code = form.Code.Trim().ToUpperInvariant();
        entity.Title = form.Title.Trim();
        entity.Description = form.Description?.Trim();
        entity.CreditHours = form.CreditHours;
        entity.ContactHours = form.ContactHours;
        entity.Level = form.Level;
        entity.CourseType = form.CourseType;
        entity.DepartmentId = form.DepartmentId;
        entity.IsLab = form.IsLab;
        entity.IsActive = form.IsActive;
    }

    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        CourseFormDto form,
        Course? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var code = form.Code.Trim().ToUpperInvariant();

        if (await _courses.AnyAsync(x => x.Code == code && (existing == null || x.Id != existing.Id), cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_code", $"A course with code '{code}' already exists."));
        }

        // Level encodes the year of study. A course that is not a multiple of 100 breaks
        // the "which year can take this" logic in the registration engine.
        if (form.Level % 100 != 0)
        {
            errors.Add(Error.Validation(
                "invalid_level", "Course level must be a multiple of 100 (100, 200, 300, 400…)."));
        }

        return errors;
    }

    protected override IQueryable<Course> ApplyFilters(IQueryable<Course> query, ListQuery filter)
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
            query = query.Where(x => x.Code.Contains(term) || x.Title.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Course> ApplyOrdering(IQueryable<Course> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.Code).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.Code).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _courses.ListAsync(
            _courses.ListQueryable().OrderBy(x => x.Code),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }
}