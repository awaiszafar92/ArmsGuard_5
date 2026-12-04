using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ARMSGUARD.Hubs;

[AllowAnonymous]
public sealed class CatalogUpdatesHub(ILogger<CatalogUpdatesHub> logger) : Hub
{
    public override Task OnConnectedAsync()
    {
        logger.LogDebug("Catalog client connected (ConnectionId: {ConnectionId}).", Context.ConnectionId);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        logger.LogDebug("Catalog client disconnected (ConnectionId: {ConnectionId}).", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
