using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace CampusConnect.Infrastructure.Data;

/// <summary>
/// Used only by the EF Core tooling (dotnet ef migrations / database update) so those
/// commands can construct the context without booting the whole web application.
/// Connection details come from environment variables or user secrets, never hardcoded.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                           ?? "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            // Reads ConnectionStrings__DefaultConnection from the environment or user secrets.
            .AddEnvironmentVariables()
            .Build();

        // No silent fallback. A missing connection string must fail the command loudly:
        // defaulting here previously caused a migration to be applied to a different
        // database than the application actually uses.
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured. Set it before running " +
                "EF commands, for example: " +
                "$env:ConnectionStrings__DefaultConnection=" +
                "'Server=.\\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True'");
        }

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
        {
            sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
            sql.EnableRetryOnFailure(maxRetryCount: 3);
        });

        return new AppDbContext(optionsBuilder.Options);
    }
}