using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ARMSGUARD.Tests.Services;

public sealed class CatalogCacheServiceTests
{
    [Fact]
    public async Task GetAllWeaponsAsync_CachesResultAndAvoidsDuplicateRepositoryCalls()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var repo = new Mock<IWeaponRepository>();
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Weapon { WeaponId = 1, Name = "Atlas Compact", Category = "Handguns" }]);

        var service = new CatalogCacheService(cache, repo.Object, new CatalogCacheMetrics(), NullLogger<CatalogCacheService>.Instance);

        var first = await service.GetAllWeaponsAsync();
        var second = await service.GetAllWeaponsAsync();

        Assert.Single(first);
        Assert.Single(second);
        repo.Verify(r => r.GetAllAsync(It.IsAny<CancellationToken>()), Times.Once);

        var diagnostics = service.GetDiagnostics();
        Assert.Equal(1, diagnostics.Misses);
        Assert.Equal(1, diagnostics.Hits);
        Assert.True(diagnostics.IsCatalogCached);
    }

    [Fact]
    public async Task InvalidateCatalogCache_EvictsStaleDataAndReloadsUpdatedWeapon()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var repo = new Mock<IWeaponRepository>();

        var version = 1;
        repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Weapon { WeaponId = 1, Name = $"Atlas v{version}", Category = "Handguns" });
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => [new Weapon { WeaponId = 1, Name = $"Atlas v{version}", Category = "Handguns" }]);

        var service = new CatalogCacheService(cache, repo.Object, new CatalogCacheMetrics(), NullLogger<CatalogCacheService>.Instance);

        var initial = await service.GetWeaponByIdAsync(1);
        Assert.Equal("Atlas v1", initial!.Name);

        // Simulate DB update + cache invalidation
        version = 2;
        service.InvalidateCatalogCache(1);

        var refreshed = await service.GetWeaponByIdAsync(1);
        Assert.Equal("Atlas v2", refreshed!.Name);
        Assert.Equal(1, service.GetDiagnostics().InvalidationCount);
        repo.Verify(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task GetWeaponByIdAsync_WithInvalidId_ReturnsNullWithoutQueryingRepository()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var repo = new Mock<IWeaponRepository>();
        var service = new CatalogCacheService(cache, repo.Object, new CatalogCacheMetrics(), NullLogger<CatalogCacheService>.Instance);

        var result = await service.GetWeaponByIdAsync(0);

        Assert.Null(result);
        repo.Verify(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
