using CampusConnect.Domain.Common;

// NOTE: no EntityFrameworkCore reference here, by design. IQueryable<T> lives in
// System.Linq, so repositories can express queries without the Application layer
// depending on EF Core. This is enforced by CleanArchitectureTests.

namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Generic read/write repository. Concrete repositories add query methods rather than
/// pushing query specifics into controllers.
/// </summary>
public interface IGenericRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exposes the underlying tracked-free queryable so a service can compose its own
    /// filters before paging. Implementations must return an AsNoTracking query.
    /// </summary>
    IQueryable<T> ListQueryable();

    /// <summary>Reads without change tracking. Use for all read-only queries.</summary>
    Task<IReadOnlyList<T>> ListAsync(
        IQueryable<T>? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Materialises a projection query.
    /// <para>
    /// Needed because <see cref="ListAsync"/> can only return entities. A DTO projection such as
    /// <c>Select(x => new Dto { Name = x.Department.Name, Count = x.Children.Count })</c> is a
    /// different element type, and it is the only way related names and child counts can be
    /// resolved in SQL. Reading those same navigation properties from an untracked entity
    /// silently yields null names and zero counts, which is exactly the bug this prevents.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<TResult>> ToListAsync<TResult>(
        IQueryable<TResult> query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pages an arbitrary projection query, preserving whatever ordering the caller applied.
    /// <para>
    /// The entity-typed overload re-applies a whitelisted sort; this one must not, because a
    /// DTO has no <c>Id</c> to fall back on and re-sorting would discard the ordering that was
    /// applied to the entity query before projection.
    /// </para>
    /// </summary>
    Task<PagedResult<TResult>> ToPagedResultAsync<TResult>(
        PagedRequest request,
        IQueryable<TResult> query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<T>> ToPagedResultAsync(
        PagedRequest request,
        IQueryable<T>? query = null,
        Func<IQueryable<T>, bool, IQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(
        IQueryable<T>? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>Existence check expressed as a predicate, translated to SQL by the provider.</summary>
    Task<bool> AnyAsync(
        System.Linq.Expressions.Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        IQueryable<T>? query = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    void Update(T entity);

    /// <summary>Soft delete for soft-deletable entities, physical delete otherwise.</summary>
    void Remove(T entity);
}