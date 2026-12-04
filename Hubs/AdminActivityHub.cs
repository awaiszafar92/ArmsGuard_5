using ARMSGUARD.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ARMSGUARD.Hubs;

[Authorize(Policy = ArmsGuardPolicies.CanViewAdminRealtime)]
public sealed class AdminActivityHub(ILogger<AdminActivityHub> logger) : Hub
{
    private static int _connectedAdmins;

    public static int ConnectedAdmins => Volatile.Read(ref _connectedAdmins);

    public override async Task OnConnectedAsync()
    {
        var count = Interlocked.Increment(ref _connectedAdmins);
        logger.LogInformation("Administrator connected to AdminActivityHub (ConnectionId: {ConnectionId}, Active: {Count}).", Context.ConnectionId, count);
        await Clients.All.SendAsync("AdminPresenceUpdated", new
        {
            connectedAdmins = count,
            timestampUtc = DateTime.UtcNow
        });
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var count = Math.Max(0, Interlocked.Decrement(ref _connectedAdmins));
        logger.LogInformation("Administrator disconnected from AdminActivityHub (ConnectionId: {ConnectionId}, Active: {Count}).", Context.ConnectionId, count);
        await Clients.All.SendAsync("AdminPresenceUpdated", new
        {
            connectedAdmins = count,
            timestampUtc = DateTime.UtcNow
        });
        await base.OnDisconnectedAsync(exception);
    }
}
