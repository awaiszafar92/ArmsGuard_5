using ARMSGUARD.Models;

namespace ARMSGUARD.Services;

public interface ICatalogCacheService
{
    Task<IReadOnlyList<Weapon>> GetAllWeaponsAsync(CancellationToken cancellationToken = default);
    Task<Weapon?> GetWeaponByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetDistinctCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetDistinctManufacturersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<string, int>> GetCategoryCountsAsync(CancellationToken cancellationToken = default);
    Task<int> GetWeaponCountAsync(CancellationToken cancellationToken = default);
    void InvalidateCatalogCache(int? weaponId = null);
    CatalogCacheDiagnostics GetDiagnostics();
}

public sealed record CatalogCacheDiagnostics(
    long Hits,
    long Misses,
    long InvalidationCount,
    DateTime? LastInvalidatedAtUtc,
    bool IsCatalogCached,
    int TrackedWeaponItemKeys);
