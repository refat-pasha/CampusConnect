using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

public interface IClassroomService : ICrudService<ClassroomDto, ClassroomFormDto>
{
    Task<IReadOnlyList<ClassroomDto>> GetAllAsync(CancellationToken cancellationToken = default);
}

public sealed class ClassroomService : CrudServiceBase<Classroom, ClassroomDto, ClassroomFormDto>, IClassroomService
{
    private readonly IGenericRepository<Classroom> _classrooms;

    public ClassroomService(IGenericRepository<Classroom> repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork) => _classrooms = repository;

    protected override string EntityName => "Classroom";

    protected override ClassroomDto MapToDto(Classroom entity) => new()
    {
        Id = entity.Id,
        Code = entity.Code,
        Building = entity.Building,
        RoomNumber = entity.RoomNumber,
        Capacity = entity.Capacity,
        RoomType = entity.RoomType.ToString(),
        HasProjector = entity.HasProjector,
        IsActive = entity.IsActive
    };

    /// <summary>Projects in SQL. No navigation properties, but kept uniform with the others.</summary>
    protected override IQueryable<ClassroomDto> ProjectToDto(IQueryable<Classroom> query)
        => query.Select(c => new ClassroomDto
        {
            Id = c.Id,
            Code = c.Code,
            Building = c.Building,
            RoomNumber = c.RoomNumber,
            Capacity = c.Capacity,
            RoomType = c.RoomType.ToString(),
            HasProjector = c.HasProjector,
            IsActive = c.IsActive
        });

    protected override void MapToEntity(ClassroomFormDto form, Classroom entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(ClassroomFormDto form, Classroom entity, bool isNew)
    {
        entity.Code = form.Code.Trim().ToUpperInvariant();
        entity.Building = form.Building?.Trim();
        entity.RoomNumber = form.RoomNumber.Trim();
        entity.Capacity = form.Capacity;
        entity.RoomType = form.RoomType;
        entity.HasProjector = form.HasProjector;
        entity.IsActive = form.IsActive;
    }

    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        ClassroomFormDto form,
        Classroom? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var code = form.Code.Trim().ToUpperInvariant();

        if (await _classrooms.AnyAsync(x => x.Code == code && (existing == null || x.Id != existing.Id), cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_code", $"A room with code '{code}' already exists."));
        }

        return errors;
    }

    protected override IQueryable<Classroom> ApplyFilters(IQueryable<Classroom> query, ListQuery filter)
    {
        if (filter.ActiveOnly)
        {
            query = query.Where(x => x.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.RoomNumber.Contains(term)
                || (x.Building != null && x.Building.Contains(term)));
        }

        return query;
    }

    protected override IQueryable<Classroom> ApplyOrdering(IQueryable<Classroom> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.Code).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.Code).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<ClassroomDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _classrooms.ListAsync(
            _classrooms.ListQueryable().OrderBy(x => x.Code),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }
}