namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Commits a set of changes as one unit of work, so a use case writes atomically.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Persists all pending changes. Returns the number of affected rows.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}