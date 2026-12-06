using CampusConnect.Application.Services.Reporting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusConnect.Infrastructure.Jobs;

/// <summary>Configuration for the audit-retention sweep.</summary>
public sealed class AuditRetentionOptions
{
    public const string SectionName = "AuditRetention";

    /// <summary>Days of audit history to keep. Clamped again by the service.</summary>
    public int RetentionDays { get; set; } = 365;

    /// <summary>
    /// How often to sweep, in hours. Daily by default: the table grows one row per change, and
    /// a daily purge keeps it bounded without competing with request traffic.
    /// </summary>
    public double IntervalHours { get; set; } = 24;

    /// <summary>
    /// Runs the first sweep shortly after startup. Off by default so a restart loop cannot
    /// repeatedly sweep a large table; the manual SuperAdmin button remains for on-demand runs.
    /// </summary>
    public bool RunOnStartup { get; set; }
}

/// <summary>
/// Runs <see cref="IAuditService.PurgeOlderThanAsync"/> on a timer.
/// <para>
/// The purge was implemented and unit-tested in an earlier phase but nothing called it, so
/// <c>AuditLogs</c> grew without bound and the retention policy was documentation rather than
/// behaviour. This is the host that makes it real.
/// </para>
/// <para>
/// Deliberately a <see cref="BackgroundService"/> rather than a Hangfire recurring job: the
/// project already references Hangfire, but nothing schedules through it, and adding a
/// SQL-backed scheduler here would need its own table and lock. A hosted timer needs neither.
/// </para>
/// <para>
/// Concurrency: the sweep runs in its own scope, so it gets its own <c>DbContext</c> rather
/// than borrowing a request's. Two instances would each sweep — the delete is idempotent
/// (delete-by-id), so a double run removes nothing twice, it only costs one extra query.
/// </para>
/// </summary>
public sealed class AuditRetentionJob(
    IServiceScopeFactory scopeFactory,
    IOptions<AuditRetentionOptions> options,
    ILogger<AuditRetentionJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        var interval = TimeSpan.FromHours(
            settings.IntervalHours is > 0 and <= 24 * 30 ? settings.IntervalHours : 24);

        logger.LogInformation(
            "Audit retention job started. Keeping {Days} day(s), sweeping every {Interval}.",
            settings.RetentionDays, interval);

        if (settings.RunOnStartup)
        {
            // A short delay keeps the first sweep out of the startup critical path, where the
            // database may still be applying migrations.
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                await SweepAsync(settings.RetentionDays, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        using var timer = new PeriodicTimer(interval);

        while (await WaitForNextTickAsync(timer, stoppingToken))
        {
            await SweepAsync(settings.RetentionDays, stoppingToken);
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken token)
    {
        try
        {
            return await timer.WaitForNextTickAsync(token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task SweepAsync(int retentionDays, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();

            var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();

            var result = await audit.PurgeOlderThanAsync(retentionDays, stoppingToken);

            if (result.Removed > 0)
            {
                logger.LogInformation(
                    "Audit retention removed {Removed} of {Examined} row(s) older than {Cutoff:yyyy-MM-dd}.",
                    result.Removed, result.Examined, result.Cutoff);
            }
            else
            {
                logger.LogDebug("Audit retention found nothing to remove.");
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down mid-sweep is expected; the next run resumes from the same cutoff.
        }
        catch (Exception ex)
        {
            // Never let a failed sweep kill the host. The next tick retries, and the failure is
            // visible in the log rather than as a crashed process.
            logger.LogError(ex, "Audit retention sweep failed. It will retry on the next tick.");
        }
    }
}
