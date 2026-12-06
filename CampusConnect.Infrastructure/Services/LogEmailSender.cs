using CampusConnect.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Infrastructure.Services;

/// <summary>
/// Development email sender: records the message instead of delivering it.
/// <para>
/// The body is written out only when <c>Email:LogBody</c> is explicitly enabled, and never
/// outside Development. That switch exists because the alternative — logging message bodies
/// unconditionally so a developer can click a reset link — is what leaked a reversible
/// password-reset token into the production log, giving anyone with log access account
/// takeover. Skipping the body by default keeps the convenience opt-in and the leak opt-out.
/// </para>
/// </summary>
public sealed class LogEmailSender(
    ILogger<LogEmailSender> logger,
    IConfiguration configuration,
    IHostEnvironment environment) : IEmailSender
{
    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        var logBody = environment.IsDevelopment()
            && configuration.GetValue("Email:LogBody", false);

        if (logBody)
        {
            // Development opt-in. The link is only reachable here, on a developer machine, with
            // the switch turned on deliberately.
            logger.LogWarning(
                "DEV EMAIL (Email:LogBody is on) to {ToEmail} | Subject: {Subject} | Body: {Body}",
                toEmail, subject, htmlBody);
        }
        else
        {
            logger.LogInformation(
                "Email to {ToEmail} | Subject: {Subject} | Body length: {BodyLength}. "
                + "Set Email:LogBody=true in Development to print the body.",
                toEmail, subject, htmlBody.Length);
        }

        return Task.CompletedTask;
    }
}
