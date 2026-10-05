namespace CampusConnect.Infrastructure.Hubs;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// Pushes live notifications to signed-in browsers.
/// </summary>
/// <remarks>
/// Connections are grouped by user id, which comes from the authenticated claim rather than a
/// query string. A connection parameter is attacker-controllable, so grouping on one would let
/// any caller subscribe to another user's notifications.
/// </remarks>
[Authorize]
public sealed class NotificationHub : Hub
{
    public const string ReceiveMethod = "receiveNotification";

    public override async Task OnConnectedAsync()
    {
        // The user id comes from the authenticated claim, never from a query string. A connection
        // parameter is attacker-controllable, so grouping on one would let any caller subscribe
        // to another user's notifications.
        var userId = Context.UserIdentifier;

        if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var id))
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId, UserGroup(id), Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;

        if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var id))
        {
            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId, UserGroup(id), Context.ConnectionAborted);
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Group name for one user's private channel.</summary>
    public static string UserGroup(Guid userId) => $"user:{userId}";
}