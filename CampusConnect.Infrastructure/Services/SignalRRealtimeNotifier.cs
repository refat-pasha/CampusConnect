namespace CampusConnect.Infrastructure.Services;

using CampusConnect.Application.Interfaces;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// Pushes notifications to connected clients over SignalR, replacing the Phase 1-9 logging
/// placeholder.
/// </summary>
/// <remarks>
/// Every send is wrapped so a SignalR failure never reaches the caller. The database row is
/// written before this runs and is the durable record: a user with no open tab, or a hub that
/// has restarted, still finds the notification in their feed. Letting a push failure abort the
/// business operation that triggered it would be strictly worse.
/// </remarks>
public sealed class SignalRRealtimeNotifier(
    IHubContext<NotificationHub> hub,
    IServiceScopeFactory scopeFactory,
    ILogger<SignalRRealtimeNotifier> logger) : IRealtimeNotifier
{
    public async Task NotifyUserAsync(
        Guid userId,
        string title,
        string message,
        string? actionUrl = null,
        CancellationToken cancellationToken = default)
        => await SendAsync(NotificationHub.UserGroup(userId), title, message, actionUrl, cancellationToken);

    public async Task NotifyRoleAsync(
        string role,
        string title,
        string message,
        string? actionUrl = null,
        CancellationToken cancellationToken = default)
    {
        // Connections join a per-user group rather than a per-role group, so a role push has to
        // be fanned out to the users who actually hold the role.
        var userIds = await ResolveRoleAsync(role, cancellationToken);

        foreach (var userId in userIds)
        {
            await SendAsync(NotificationHub.UserGroup(userId), title, message, actionUrl, cancellationToken);
        }
    }

    private async Task SendAsync(
        string group,
        string title,
        string message,
        string? actionUrl,
        CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.Group(group).SendAsync(
                NotificationHub.ReceiveMethod,
                new { title, message, actionUrl },
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex, "Realtime push to {Group} failed; the notification is still stored.", group);
        }
    }

    /// <summary>
    /// Resolves the users holding a role.
    /// </summary>
    /// <remarks>
    /// A scope is opened because this is a singleton and <c>AppDbContext</c> is scoped; using the
    /// injected context directly would capture it for the application's lifetime and throw once
    /// the first request ended.
    /// </remarks>
    private async Task<IReadOnlyList<Guid>> ResolveRoleAsync(
        string role,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return [];
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // The role name is joined explicitly: IdentityUserRole carries only the two ids, so the
            // navigation property has to be declared before it can be filtered on.
            return await (
                from userRole in db.UserRoles.AsNoTracking()
                join appRole in db.Roles.AsNoTracking() on userRole.RoleId equals appRole.Id
                where appRole.Name == role
                select userRole.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not resolve role {Role} for a live push.", role);
            return [];
        }
    }
}