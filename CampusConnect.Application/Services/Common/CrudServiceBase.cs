using CampusConnect.Application.Common;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Exceptions;

namespace CampusConnect.Application.Services.Common;

/// <summary>
/// Shared CRUD behaviour for academic master data, so every service implements only what
/// is genuinely specific to it. Avoids the seven near-identical service classes that a
/// naive implementation would produce.
/// </summary>
public abstract class CrudServiceBase<TEntity, TDto, TFormDto> : ICrudService<TDto, TFormDto>
    where TEntity : SoftDeletableEntity, new()
    where TDto : class
    where TFormDto : class
{
    protected CrudServiceBase(
        IGenericRepository<TEntity> repository,
        IUnitOfWork unitOfWork)
    {
        Repository = repository;
        UnitOfWork = unitOfWork;
    }

    protected IGenericRepository<TEntity> Repository { get; }

    protected IUnitOfWork UnitOfWork { get; }

    /// <summary>Entity name used in error messages and audit entries.</summary>
    protected abstract string EntityName { get; }

    /// <summary>Projects an entity to its list/detail DTO.</summary>
    protected abstract TDto MapToDto(TEntity entity);

    /// <summary>Copies validated form values onto a new entity.</summary>
    protected abstract void MapToEntity(TFormDto form, TEntity entity);

    /// <summary>Copies validated form values onto an existing entity.</summary>
    protected abstract void MapToEntity(TFormDto form, TEntity entity, bool isNew);

    /// <summary>
    /// Validates business rules beyond field validation, e.g. duplicate codes.
    /// Returning errors rather than throwing keeps expected failures explicit.
    /// </summary>
    protected abstract Task<IReadOnlyList<Error>> ValidateAsync(
        TFormDto form,
        TEntity? existing,
        CancellationToken cancellationToken);

    /// <summary>Applies search/filter predicates specific to this entity.</summary>
    protected abstract IQueryable<TEntity> ApplyFilters(IQueryable<TEntity> query, ListQuery filter);

    /// <summary>
    /// Orders results. Always supplies a deterministic order (with Id as the tie-breaker)
    /// so paging cannot return duplicates or skip rows.
    /// </summary>
    protected abstract IQueryable<TEntity> ApplyOrdering(IQueryable<TEntity> query, ListQuery filter);

    public virtual async Task<PagedResult<TDto>> GetPagedAsync(
        ListQuery filter,
        CancellationToken cancellationToken = default)
    {
        var query = ApplyFilters(Repository.ListQueryable(), filter);

        var result = await Repository.ToPagedResultAsync(
            filter,
            query,
            (q, ascending) => ApplyOrdering(q, filter),
            cancellationToken);

        var items = result.Items.Select(MapToDto).ToList();

        return PagedResult<TDto>.From(items, result.TotalCount, filter);
    }

    public virtual async Task<TDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await Repository.GetByIdAsync(id, cancellationToken);

        return entity is null ? null : MapToDto(entity);
    }

    /// <summary>Loads the entity or throws a 404-mapped exception.</summary>
    public virtual async Task<TEntity> GetEntityOrThrowAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await Repository.GetByIdAsync(id, cancellationToken);

        return entity ?? throw new EntityNotFoundException(EntityName, id);
    }

    public virtual async Task<Result<TDto>> CreateAsync(
        TFormDto form,
        CancellationToken cancellationToken = default)
    {
        var entity = new TEntity();

        var errors = await ValidateAsync(form, existing: null, cancellationToken);
        if (errors.Count > 0)
        {
            return Result<TDto>.Fail(errors[0]);
        }

        MapToEntity(form, entity);

        await Repository.AddAsync(entity, cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);

        return Result<TDto>.Success(MapToDto(entity));
    }

    public virtual async Task<Result<TDto>> UpdateAsync(
        Guid id,
        TFormDto form,
        CancellationToken cancellationToken = default)
    {
        var entity = await GetEntityOrThrowAsync(id, cancellationToken);

        var errors = await ValidateAsync(form, entity, cancellationToken);
        if (errors.Count > 0)
        {
            return Result<TDto>.Fail(errors[0]);
        }

        MapToEntity(form, entity, isNew: false);

        Repository.Update(entity);
        await UnitOfWork.SaveChangesAsync(cancellationToken);

        return Result<TDto>.Success(MapToDto(entity));
    }

    /// <summary>
    /// Soft deletes the record. Business history is preserved; the interceptor converts the
    /// removal and a global query filter hides it from normal reads.
    /// </summary>
    public virtual async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await GetEntityOrThrowAsync(id, cancellationToken);

        Repository.Remove(entity);
        await UnitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}