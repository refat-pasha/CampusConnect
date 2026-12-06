using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

public interface IProgramService : ICrudService<ProgramDto, ProgramFormDto>
{
    Task<IReadOnlyList<ProgramDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Programs belonging to a department, for dropdowns.</summary>
    Task<IReadOnlyList<ProgramDto>> GetByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default);
}

public sealed class ProgramService : CrudServiceBase<Program, ProgramDto, ProgramFormDto>, IProgramService
{
    private readonly IProgramRepository _programs;

    public ProgramService(IProgramRepository repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork) => _programs = repository;

    protected override string EntityName => "Program";

    protected override ProgramDto MapToDto(Program entity) => new()
    {
        Id = entity.Id,
        Code = entity.Code,
        Name = entity.Name,
        Description = entity.Description,
        Level = entity.Level.ToString(),
        DurationInSemesters = entity.DurationInSemesters,
        TotalCreditsRequired = entity.TotalCreditsRequired,
        DepartmentId = entity.DepartmentId,
        DepartmentName = entity.Department?.Name ?? string.Empty,
        IsActive = entity.IsActive,
        StudentCount = entity.Students.Count,
        CourseCount = entity.Curriculum.Count
    };

    /// <summary>
    /// Projects in SQL so the department name and the student/curriculum counts are real.
    /// Reading them from an untracked entity yields an empty graph, i.e. a blank department
    /// and two zeroes.
    /// </summary>
    protected override IQueryable<ProgramDto> ProjectToDto(IQueryable<Program> query)
        => query.Select(p => new ProgramDto
        {
            Id = p.Id,
            Code = p.Code,
            Name = p.Name,
            Description = p.Description,
            Level = p.Level.ToString(),
            DurationInSemesters = p.DurationInSemesters,
            TotalCreditsRequired = p.TotalCreditsRequired,
            DepartmentId = p.DepartmentId,
            DepartmentName = p.Department != null ? p.Department.Name : string.Empty,
            IsActive = p.IsActive,
            StudentCount = p.Students.Count,
            CourseCount = p.Curriculum.Count
        });

    protected override void MapToEntity(ProgramFormDto form, Program entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(ProgramFormDto form, Program entity, bool isNew)
    {
        entity.Code = form.Code.Trim().ToUpperInvariant();
        entity.Name = form.Name.Trim();
        entity.Description = form.Description?.Trim();
        entity.Level = form.Level;
        entity.DurationInSemesters = form.DurationInSemesters;
        entity.TotalCreditsRequired = form.TotalCreditsRequired;
        entity.DepartmentId = form.DepartmentId;
        entity.IsActive = form.IsActive;
    }

    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        ProgramFormDto form,
        Program? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var code = form.Code.Trim().ToUpperInvariant();

        if (await Repository.AnyAsync(x => x.Code == code && (existing == null || x.Id != existing.Id), cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_code", $"A program with code '{code}' already exists."));
        }

        return errors;
    }

    protected override IQueryable<Program> ApplyFilters(IQueryable<Program> query, ListQuery filter)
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
            query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Program> ApplyOrdering(IQueryable<Program> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.Name).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<ProgramDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        // Names and counts are resolved by the repository projection; the Application layer
        // never touches EF navigation properties directly.
        return await _programs.ListWithDetailsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProgramDto>> GetByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var all = await _programs.ListWithDetailsAsync(cancellationToken);

        return all.Where(p => p.DepartmentId == departmentId).ToList();
    }
}