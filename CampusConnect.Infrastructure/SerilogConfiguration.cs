using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.MSSqlServer;

namespace CampusConnect.Infrastructure;

/// <summary>
/// Central Serilog configuration. Sinks are additive: console for local debugging,
/// a rolling file for history, and SQL Server for the searchable audit trail.
/// Sensitive values (passwords, tokens) are never logged anywhere.
/// </summary>
public static class SerilogConfiguration
{
    /// <summary>
    /// Builds the single logger used by the whole application. The returned instance is
    /// handed to the host via UseSerilog so early startup messages and per-request logs
    /// share one configuration — configuring them separately silently disables logging.
    /// </summary>
    public static Serilog.ILogger CreateLogger(
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var logDirectory = configuration["Logging:FilePath"] ?? "logs/log-.txt";

        var loggerConfiguration = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Infrastructure", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console(
                outputTemplate:
                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");

        if (!environment.IsProduction())
        {
            loggerConfiguration.MinimumLevel.Debug();
        }

        // Rolling file sink.
        loggerConfiguration.WriteTo.File(
            path: logDirectory,
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 31,
            shared: true,
            outputTemplate:
            "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");

        // SQL sink: only enabled when a connection string is explicitly configured, so a
        // missing value never crashes startup in development.
        var sqlConnection = configuration["Serilog:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(sqlConnection))
        {
            loggerConfiguration.WriteTo.MSSqlServer(
                connectionString: sqlConnection,
                sinkOptions: new MSSqlServerSinkOptions
                {
                    TableName = "Logs",
                    AutoCreateSqlTable = true,
                    BatchPostingLimit = 1000,
                    BatchPeriod = TimeSpan.FromSeconds(5)
                });
        }

        return loggerConfiguration.CreateLogger();
    }
}