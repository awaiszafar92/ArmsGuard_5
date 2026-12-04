namespace ARMSGUARD.Authorization;

public static class ArmsGuardPolicies
{
    public const string RequireAdministrator = "RequireAdministrator";
    public const string RequireAuthenticatedMember = "RequireAuthenticatedMember";
    public const string CanManageCatalog = "CanManageCatalog";
    public const string CanManageUsers = "CanManageUsers";
    public const string CanViewAdminRealtime = "CanViewAdminRealtime";
}
