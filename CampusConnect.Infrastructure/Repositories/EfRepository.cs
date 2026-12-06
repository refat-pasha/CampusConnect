using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IGenericRepository{T}"/>. Reads are untracked by
/// default so queries stay fast; writes go through the change tracker.
/// </summary>
public class EfRepository<T> : IGenericRepository<T> where T : BaseEntity
{
    protected readonly AppDbContext Context;
    protected readonly DbSet<T> DbSet;

    public EfRepository(AppDbContext context)
    {
        Context = context;
        DbSet = context.Set<T>();
    }

    public virtual Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    /// <inheritdoc />
    public virtual IQueryable<T> ListQueryable() => DbSet.AsNoTracking();

    public virtual async Task<IReadOnlyList<T>> ListAsync(
        IQueryable<T>? query = null,
        CancellationToken cancellationToken = default)
        => await (query ?? DbSet).AsNoTracking().ToListAsync(cancellationToken);

    /// <summary>
    /// Materialises a DTO projection. The query is already the projection, so no
    /// <c>AsNoTracking</c> is needed: a projection never materialises tracked entities.
    /// </summary>
    public virtual async Task<IReadOnlyList<TResult>> ToListAsync<TResult>(
        IQueryable<TResult> query,
        CancellationToken cancellationToken = default)
        => await query.ToListAsync(cancellationToken);

    /// <summary>
    /// Pages a projection query. The caller applies filtering and ordering to the entity query
    /// first; this only counts and takes the requested window, so the SQL ORDER BY survives into
    /// the projected shape.
    /// </summary>
    public virtual async Task<PagedResult<TResult>> ToPagedResultAsync<TResult>(
        PagedRequest request,
        IQueryable<TResult> query,
        CancellationToken cancellationToken = default)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip(request.Skip).Take(request.PageSizeSafe).ToListAsync(cancellationToken);

        return PagedResult<TResult>.From(items, total, request);
    }

    public virtual async Task<PagedResult<T>> ToPagedResultAsync(
        PagedRequest request,
        IQueryable<T>? query = null,
        Func<IQueryable<T>, bool, IQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        var source = (query ?? DbSet).AsNoTracking();
        var total = await source.CountAsync(cancellationToken);

        var ordered = ApplySorting(source, request, orderBy);
        var items = await ordered.Skip(request.Skip).Take(request.PageSizeSafe).ToListAsync(cancellationToken);

        return PagedResult<T>.From(items, total, request);
    }

    public virtual Task<bool> AnyAsync(IQueryable<T>? query = null, CancellationToken cancellationToken = default)
        => (query ?? DbSet).AsNoTracking().AnyAsync(cancellationToken);

    /// <inheritdoc />
    public virtual Task<bool> AnyAsync(
        System.Linq.Expressions.Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().AnyAsync(predicate, cancellationToken);

    public virtual async Task<int> CountAsync(IQueryable<T>? query = null, CancellationToken cancellationToken = default)
        => await (query ?? DbSet).AsNoTracking().CountAsync(cancellationToken);

    public virtual async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        => await DbSet.AddAsync(entity, cancellationToken);

    public virtual void Update(T entity) => DbSet.Update(entity);

    public virtual void Remove(T entity) => DbSet.Remove(entity);

    /// <summary>
    /// Applies ordering using a caller-supplied expression.
    ///
    /// Ordering deliberately does NOT use a runtime expression parser fed by a
    /// client-supplied column name. Each concrete repository passes an explicitly
    /// whitelisted lambda instead, which means:
    ///   - a tampered "sortBy" value cannot alter the generated SQL, and
    ///   - the sort is compiled rather than parsed on every request.
    /// Absent ordering falls back to a stable Id order so paging stays deterministic.
    /// </summary>
    private static IQueryable<T> ApplySorting(
        IQueryable<T> source,
        PagedRequest request,
        Func<IQueryable<T>, bool, IQueryable<T>>? orderBy)
    {
        if (orderBy is null)
        {
            return source.OrderBy(x => x.Id);
        }

        return orderBy(source, request.SortDirection == SortDirection.Ascending);
    }
}