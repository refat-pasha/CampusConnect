using CampusConnect.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Infrastructure.Services;

/// <summary>
/// Development email sender: writes the message to the log instead of sending it.
/// Phase 2 introduces an SMTP implementation selected by configuration.
/// </summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Email to {ToEmail} | Subject: {Subject} | Body length: {BodyLength}",
            toEmail, subject, htmlBody.Length);

        return Task.CompletedTask;
    }
}