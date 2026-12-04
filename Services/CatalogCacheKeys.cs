namespace ARMSGUARD.Services;

public static class CatalogCacheKeys
{
    public const string AllWeapons = "ArmsGuard:Catalog:AllWeapons";
    public const string Categories = "ArmsGuard:Catalog:Categories";
    public const string Manufacturers = "ArmsGuard:Catalog:Manufacturers";
    public const string CategoryCounts = "ArmsGuard:Catalog:CategoryCounts";
    public const string WeaponCount = "ArmsGuard:Catalog:WeaponCount";
    public const string WeaponByIdPrefix = "ArmsGuard:Catalog:Weapon:";

    public static string WeaponById(int weaponId) => $"{WeaponByIdPrefix}{weaponId}";
}
