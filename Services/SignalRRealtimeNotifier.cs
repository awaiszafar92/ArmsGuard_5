using ARMSGUARD.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ARMSGUARD.Services;

public sealed class SignalRRealtimeNotifier(
    IHubContext<AdminActivityHub> adminHub,
    IHubContext<CatalogUpdatesHub> catalogHub) : IRealtimeNotifier
{
    public Task NotifyEnquiryCreatedAsync(int enquiryId, string itemName, string status, int pendingCount, CancellationToken cancellationToken = default) =>
        adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "EnquiryCreated",
            severity = "warning",
            title = "New Marketplace Enquiry",
            message = $"Enquiry #{enquiryId} submitted for {itemName} ({status}).",
            enquiryId,
            itemName,
            status,
            pendingCount,
            timestampUtc = DateTime.UtcNow
        }, cancellationToken);

    public Task NotifyEnquiryUpdatedAsync(int enquiryId, string itemName, string status, int pendingCount, CancellationToken cancellationToken = default) =>
        adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "EnquiryUpdated",
            severity = "info",
            title = "Enquiry Status Updated",
            message = $"Enquiry #{enquiryId} ({itemName}) is now {status}.",
            enquiryId,
            itemName,
            status,
            pendingCount,
            timestampUtc = DateTime.UtcNow
        }, cancellationToken);

    public Task NotifyEnquiryDeletedAsync(int enquiryId, int pendingCount, CancellationToken cancellationToken = default) =>
        adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "EnquiryDeleted",
            severity = "secondary",
            title = "Enquiry Removed",
            message = $"Marketplace enquiry #{enquiryId} was deleted.",
            enquiryId,
            pendingCount,
            timestampUtc = DateTime.UtcNow
        }, cancellationToken);

    public async Task NotifyCatalogChangedAsync(string action, string weaponName, string category, int totalWeapons, CancellationToken cancellationToken = default)
    {
        var timestampUtc = DateTime.UtcNow;

        await adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "CatalogChanged",
            severity = "primary",
            title = $"Catalog {action}",
            message = $"\"{weaponName}\" ({category}) was {action.ToLowerInvariant()}.",
            action,
            weaponName,
            category,
            totalWeapons,
            timestampUtc
        }, cancellationToken);

        await catalogHub.Clients.All.SendAsync("CatalogChanged", new
        {
            action,
            weaponName,
            category,
            totalWeapons,
            timestampUtc
        }, cancellationToken);
    }

    public Task NotifyCacheInvalidatedAsync(long invalidationCount, CancellationToken cancellationToken = default) =>
        adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "CacheInvalidated",
            severity = "success",
            title = "Catalog Cache Refreshed",
            message = $"In-memory catalog cache cleared (total invalidations: {invalidationCount}).",
            invalidationCount,
            timestampUtc = DateTime.UtcNow
        }, cancellationToken);

    public Task NotifyUserAccessUpdatedAsync(string actionSummary, CancellationToken cancellationToken = default) =>
        adminHub.Clients.All.SendAsync("AdminActivity", new
        {
            eventType = "UserAccessUpdated",
            severity = "info",
            title = "Account Access Updated",
            message = actionSummary,
            timestampUtc = DateTime.UtcNow
        }, cancellationToken);
}
