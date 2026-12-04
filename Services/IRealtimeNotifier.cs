namespace ARMSGUARD.Services;

public interface IRealtimeNotifier
{
    Task NotifyEnquiryCreatedAsync(int enquiryId, string itemName, string status, int pendingCount, CancellationToken cancellationToken = default);
    Task NotifyEnquiryUpdatedAsync(int enquiryId, string itemName, string status, int pendingCount, CancellationToken cancellationToken = default);
    Task NotifyEnquiryDeletedAsync(int enquiryId, int pendingCount, CancellationToken cancellationToken = default);
    Task NotifyCatalogChangedAsync(string action, string weaponName, string category, int totalWeapons, CancellationToken cancellationToken = default);
    Task NotifyCacheInvalidatedAsync(long invalidationCount, CancellationToken cancellationToken = default);
    Task NotifyUserAccessUpdatedAsync(string actionSummary, CancellationToken cancellationToken = default);
}
