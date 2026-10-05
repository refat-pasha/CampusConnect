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