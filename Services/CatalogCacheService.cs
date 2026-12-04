using System.Collections.Concurrent;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace ARMSGUARD.Services;

public sealed class CatalogCacheService(
    IMemoryCache memoryCache,
    IWeaponRepository weaponRepository,
    CatalogCacheMetrics metrics,
    ILogger<CatalogCacheService> logger) : ICatalogCacheService
{
    private static readonly TimeSpan DefaultSlidingExpiration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DefaultAbsoluteExpiration = TimeSpan.FromMinutes(15);

    public Task<IReadOnlyList<Weapon>> GetAllWeaponsAsync(CancellationToken cancellationToken = default) =>
        GetOrCreateAsync(
            CatalogCacheKeys.AllWeapons,
            () => weaponRepository.GetAllAsync(cancellationToken));

    public async Task<Weapon?> GetWeaponByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return null;
        }

        var key = CatalogCacheKeys.WeaponById(id);
        if (memoryCache.TryGetValue(key, out Weapon? cached))
        {
            metrics.RecordHit();
            return cached;
        }

        metrics.RecordMiss();
        var weapon = await weaponRepository.GetByIdAsync(id, cancellationToken);
        if (weapon is not null)
        {
            memoryCache.Set(key, weapon, CreateOptions());
            metrics.TrackWeaponId(id);
        }

        return weapon;
    }

    public Task<IReadOnlyList<string>> GetDistinctCategoriesAsync(CancellationToken cancellationToken = default) =>
        GetOrCreateAsync(
            CatalogCacheKeys.Categories,
            () => weaponRepository.GetDistinctCategoriesAsync(cancellationToken));

    public Task<IReadOnlyList<string>> GetDistinctManufacturersAsync(CancellationToken cancellationToken = default) =>
        GetOrCreateAsync(
            CatalogCacheKeys.Manufacturers,
            () => weaponRepository.GetDistinctManufacturersAsync(cancellationToken));

    public Task<IReadOnlyDictionary<string, int>> GetCategoryCountsAsync(CancellationToken cancellationToken = default) =>
        GetOrCreateAsync(
            CatalogCacheKeys.CategoryCounts,
            () => weaponRepository.GetCategoryCountsAsync(cancellationToken));

    public Task<int> GetWeaponCountAsync(CancellationToken cancellationToken = default) =>
        GetOrCreateAsync(
            CatalogCacheKeys.WeaponCount,
            () => weaponRepository.GetCountAsync(cancellationToken));

    public void InvalidateCatalogCache(int? weaponId = null)
    {
        memoryCache.Remove(CatalogCacheKeys.AllWeapons);
        memoryCache.Remove(CatalogCacheKeys.Categories);
        memoryCache.Remove(CatalogCacheKeys.Manufacturers);
        memoryCache.Remove(CatalogCacheKeys.CategoryCounts);
        memoryCache.Remove(CatalogCacheKeys.WeaponCount);

        if (weaponId is > 0)
        {
            memoryCache.Remove(CatalogCacheKeys.WeaponById(weaponId.Value));
            metrics.UntrackWeaponId(weaponId.Value);
        }
        else
        {
            foreach (var trackedId in metrics.DrainTrackedWeaponIds())
            {
                memoryCache.Remove(CatalogCacheKeys.WeaponById(trackedId));
            }
        }

        metrics.RecordInvalidation();
        logger.LogInformation("ArmsGuard catalog cache invalidated (weaponId: {WeaponId}).", weaponId);
    }

    public CatalogCacheDiagnostics GetDiagnostics() =>
        metrics.GetSnapshot(memoryCache.TryGetValue(CatalogCacheKeys.AllWeapons, out _));

    private async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory)
    {
        if (memoryCache.TryGetValue(key, out T? cached) && cached is not null)
        {
            metrics.RecordHit();
            return cached;
        }

        metrics.RecordMiss();
        var value = await factory();
        memoryCache.Set(key, value, CreateOptions());
        return value;
    }

    private static MemoryCacheEntryOptions CreateOptions() =>
        new MemoryCacheEntryOptions()
            .SetSlidingExpiration(DefaultSlidingExpiration)
            .SetAbsoluteExpiration(DefaultAbsoluteExpiration);
}

public sealed class CatalogCacheMetrics
{
    private long _hits;
    private long _misses;
    private long _invalidations;
    private long _lastInvalidatedTicks;
    private readonly ConcurrentDictionary<int, byte> _trackedWeaponIds = new();

    public void RecordHit() => Interlocked.Increment(ref _hits);
    public void RecordMiss() => Interlocked.Increment(ref _misses);

    public void RecordInvalidation()
    {
        Interlocked.Increment(ref _invalidations);
        Interlocked.Exchange(ref _lastInvalidatedTicks, DateTime.UtcNow.Ticks);
    }

    public void TrackWeaponId(int id) => _trackedWeaponIds.TryAdd(id, 0);
    public void UntrackWeaponId(int id) => _trackedWeaponIds.TryRemove(id, out _);

    public IReadOnlyList<int> DrainTrackedWeaponIds()
    {
        var ids = _trackedWeaponIds.Keys.ToList();
        foreach (var id in ids)
        {
            _trackedWeaponIds.TryRemove(id, out _);
        }

        return ids;
    }

    public CatalogCacheDiagnostics GetSnapshot(bool isCatalogCached)
    {
        var ticks = Interlocked.Read(ref _lastInvalidatedTicks);
        DateTime? lastInvalidated = ticks > 0 ? new DateTime(ticks, DateTimeKind.Utc) : null;
        return new CatalogCacheDiagnostics(
            Hits: Interlocked.Read(ref _hits),
            Misses: Interlocked.Read(ref _misses),
            InvalidationCount: Interlocked.Read(ref _invalidations),
            LastInvalidatedAtUtc: lastInvalidated,
            IsCatalogCached: isCatalogCached,
            TrackedWeaponItemKeys: _trackedWeaponIds.Count);
    }
}
