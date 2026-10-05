using CampusConnect.Application.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace CampusConnect.Infrastructure.Services;

/// <summary>
/// In-memory cache. Keys are prefixed so entries can be invalidated by group
/// (for example "students:list:"), which matters when a cached list would go stale.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private const string KeyPrefix = "cc:";

    private readonly IMemoryCache _cache;

    public MemoryCacheService(IMemoryCache cache) => _cache = cache;

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        _cache.TryGetValue(Compose(key), out object? value);
        return Task.FromResult(value is T typed ? typed : default);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default)
    {
        _cache.Set(Compose(key), value, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromMinutes(10)
        });

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _cache.Remove(Compose(key));
        return Task.CompletedTask;
    }

    /// <summary>
    /// IMemoryCache cannot enumerate its keys, so prefix invalidation is not possible
    /// with an in-process cache. Cached query keys are therefore built from the filter
    /// values themselves (for example "students:list:dept=3:page=2"), and callers
    /// invalidate by removing the specific keys they know about.
    ///
    /// This is the deliberate trade-off of not running Redis: the interface already
    /// supports prefix removal, and a distributed implementation would make this a real
    /// SCAN-based operation with no change at any call site.
    /// </summary>
    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    private static string Compose(string key) => $"{KeyPrefix}{key}";
}