using ARMSGUARD.Services;

namespace ARMSGUARD.Models;

public sealed class AdminDashboardViewModel
{
    public IReadOnlyList<Weapon> Weapons { get; set; } = [];
    public IReadOnlyList<MarketplaceEnquiry> Enquiries { get; set; } = [];
    public IReadOnlyDictionary<string, int> CategoryCounts { get; set; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> EnquiryStatusCounts { get; set; } = new Dictionary<string, int>();
    public AdminSessionSnapshot? SessionSnapshot { get; set; }
    public CatalogCacheDiagnostics? CacheDiagnostics { get; set; }
    public int ConnectedAdmins { get; set; }
    public Weapon NewWeapon { get; set; } = new() { ImagePath = "/images/catalog-historical.svg" };
}

public sealed class AdminWeaponsViewModel
{
    public IReadOnlyList<Weapon> Weapons { get; set; } = [];
    public IReadOnlyList<string> Categories { get; set; } = [];
    public string? SearchTerm { get; set; }
    public string? SelectedCategory { get; set; }
    public Weapon NewWeapon { get; set; } = new() { ImagePath = "/images/catalog-handgun.svg" };
    public IReadOnlyList<string> AvailableImages { get; } =
    [
        "/images/catalog-handgun.svg",
        "/images/catalog-rifle.svg",
        "/images/catalog-shotgun.svg",
        "/images/catalog-historical.svg"
    ];
}

public sealed class AdminCatalogViewModel
{
    public int TotalWeapons { get; init; }
    public IReadOnlyDictionary<string, int> CategoryCounts { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<CatalogManufacturerSummary> Manufacturers { get; init; } = [];
    public IReadOnlyList<CatalogMediaAssetSummary> MediaAssets { get; init; } = [];
    public IReadOnlyList<Weapon> Weapons { get; init; } = [];
    public CatalogCacheDiagnostics? CacheDiagnostics { get; init; }
}

public sealed record CatalogManufacturerSummary(string Manufacturer, int WeaponCount, IReadOnlyList<string> Categories);

public sealed record CatalogMediaAssetSummary(string ImagePath, string Label, int UsageCount);

public sealed class AdminEnquiriesViewModel
{
    public IReadOnlyList<MarketplaceEnquiry> Enquiries { get; set; } = [];
    public IReadOnlyDictionary<string, int> StatusCounts { get; set; } = new Dictionary<string, int>();
    public string? SelectedStatus { get; set; }
    public int TotalCount { get; set; }
}

public sealed class AdminUsersViewModel
{
    public IReadOnlyList<AdminUserRowViewModel> Users { get; set; } = [];
    public string CurrentUserId { get; set; } = string.Empty;
    public int TotalUsers => Users.Count;
    public int AdministratorCount => Users.Count(user => user.IsAdministrator);
    public int LockedOutCount => Users.Count(user => user.IsLockedOut);
}

public sealed record AdminUserRowViewModel(
    string Id,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles,
    bool IsAdministrator,
    bool EmailConfirmed,
    bool IsLockedOut,
    DateTimeOffset? LockoutEnd);

public sealed class AdminSettingsViewModel
{
    public AdminSessionSnapshot SessionSnapshot { get; init; } = new(null, null, null, null, null, 0, 0, 0, "New");
    public CatalogCacheDiagnostics? CacheDiagnostics { get; init; }
    public int ConnectedAdmins { get; init; }
    public string EnvironmentName { get; init; } = string.Empty;
    public string DotNetVersion { get; init; } = string.Empty;
    public int WeaponCount { get; init; }
    public int EnquiryCount { get; init; }
    public int UserCount { get; init; }
    public bool HasDefaultConnection { get; init; }
}
