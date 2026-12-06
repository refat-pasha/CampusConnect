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

    /// <summary>Projects a tracked entity to its DTO. Used for the entity returned by a save.</summary>
    protected abstract TDto MapToDto(TEntity entity);

    /// <summary>
    /// Translates the entity query into its list DTO inside SQL. Abstract, so no service can
    /// forget it.
    /// <para>
    /// This exists because <see cref="MapToDto"/> cannot read related data. The list query runs
    /// with <c>AsNoTracking()</c> and no <c>Include</c>, so every navigation property is
    /// unpopulated: a related name becomes <c>null</c> and a child collection becomes empty, so
    /// every count silently renders as 0. The department screen shipped exactly that way —
    /// three departments each reported 0 programs, 0 courses and 0 teachers while the database
    /// held 2 programs, 8 courses and 2 teachers.
    /// </para>
    /// <para>
    /// Projecting instead of mapping turns those navigation reads into correlated subqueries
    /// that the database evaluates. Making it abstract is deliberate: an optional hook would
    /// have left the same silent bug reachable by omission, and omission fails quietly here.
    /// </para>
    /// </summary>
    protected abstract IQueryable<TDto> ProjectToDto(IQueryable<TEntity> query);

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
        // Filter and order the entity query first, then project. Ordering has to happen before
        // the projection: a DTO has no Id for a stable tie-break, and the whitelisted sort
        // lambdas are written against the entity.
        var query = ApplyOrdering(ApplyFilters(Repository.ListQueryable(), filter), filter);

        var result = await Repository.ToPagedResultAsync(
            filter,
            ProjectToDto(query),
            cancellationToken);

        return PagedResult<TDto>.From(result.Items, result.TotalCount, filter);
    }

    public virtual async Task<TDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var projected = await Repository.ToListAsync(
            ProjectToDto(Repository.ListQueryable().Where(e => e.Id == id)),
            cancellationToken);

        return projected.FirstOrDefault();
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

        return Result<TDto>.Success(await ReloadAsync(entity.Id, entity, cancellationToken));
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

        return Result<TDto>.Success(await ReloadAsync(entity.Id, entity, cancellationToken));
    }

    /// <summary>
    /// Re-reads a just-saved row through the SQL projection so the returned DTO carries real
    /// related names and counts.
    /// <para>
    /// <see cref="MapToDto"/> cannot do this: the entity was loaded without its navigations, so
    /// <c>Department?.Name</c> is null and <c>Students.Count</c> is 0 — the same failure the read
    /// paths had. The web forms only read the name out of the result, which is why this went
    /// unnoticed, but <c>POST /api/students</c> returned a body with blank program, batch and
    /// department names, and a client refreshing its row from that response blanked the columns.
    /// </para>
    /// </summary>
    private async Task<TDto> ReloadAsync(Guid id, TEntity fallback, CancellationToken cancellationToken)
    {
        var saved = await Repository.ToListAsync(
            ProjectToDto(Repository.ListQueryable().Where(e => e.Id == id)),
            cancellationToken);

        return saved.Count > 0 ? saved[0] : MapToDto(fallback);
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