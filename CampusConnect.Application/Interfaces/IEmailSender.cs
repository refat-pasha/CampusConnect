namespace CampusConnect.Application.Interfaces;

/// <summary>Standardised email sending port (password reset, email confirmation, alerts).</summary>
public interface IEmailSender
{
    Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);
}

/// <summary>Pushes notifications to connected clients over SignalR.</summary>
public interface IRealtimeNotifier
{
    Task NotifyUserAsync(
        Guid userId,
        string title,
        string message,
        string? actionUrl = null,
        CancellationToken cancellationToken = default);

    Task NotifyRoleAsync(
        string role,
        string title,
        string message,
        string? actionUrl = null,
        CancellationToken cancellationToken = default);
}