namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Cache abstraction. Backed by IMemoryCache today; the interface keeps a Redis
/// implementation possible later without touching any caller.
/// </summary>
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Removes every key beginning with the prefix, e.g. "students:list:".</summary>
    Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default);
}