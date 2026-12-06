namespace CampusConnect.Tests.Integration;

using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Contracts;
using CampusConnect.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Threading.RateLimiting;

/// <summary>
/// Boots the real application in-process for integration tests.
/// <para>
/// Uses <see cref="WebApplicationFactory{TEntryPoint}"/> so tests exercise the genuine pipeline —
/// routing, the exception middleware, the validation factory, authorization filters and the
/// rate limiter — rather than a stubbed stand-in. A test that only calls a controller method
/// directly cannot catch a broken pipeline, and the Phase 14 authorization bugs were all
/// pipeline-level.
/// </para>
/// <para>
/// The database is replaced with a shared in-memory provider. SQL Server is not available on a
/// build agent, and the in-memory provider accepts the same LINQ the repositories emit. The
/// trade-off is stated plainly: the in-memory provider does not enforce relational constraints,
/// so these tests prove application behaviour, not schema behaviour.
/// </para>
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// One database name per factory instance. Each test class gets its own, so tests in
    /// different classes cannot see each other's rows — a shared name would make results
    /// order-dependent and intermittently failing.
    /// </summary>
    private readonly string _databaseName = $"integration-{Guid.NewGuid()}";

    /// <summary>Supplies the secrets the app validates at startup.</summary>
    public const string JwtSigningKey = "integration-test-signing-key-at-least-32-chars";

    /// <summary>Password given to every user this factory creates.</summary>
    public const string TestPassword = "Integration!Pass1";

    /// <summary>
    /// Creates every role the application defines.
    /// <para>
    /// The application's own seeding only runs in the Development environment, so a Testing
    /// host has an empty role store. Identity then throws "Role ADMIN does not exist" the moment
    /// a test tries to assign one — which reads as a broken fixture rather than a missing seed.
    /// </para>
    /// </summary>
    public async Task SeedRolesAsync()
    {
        using var scope = Services.CreateScope();

        var roles = scope.ServiceProvider
            .GetRequiredService<RoleManager<ApplicationRole>>();

        foreach (var role in AppRoles.All)
        {
            // Created if absent rather than assumed: a test class may create the factory lazily
            // after another has already seeded some of them.
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new ApplicationRole
                {
                    Name = role,
                    NormalizedName = role.ToUpperInvariant(),
                    ConcurrencyStamp = Guid.NewGuid().ToString()
                });
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            // The app throws at startup when the connection string is missing, so one must be
            // present even though the provider is swapped below.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(none);Database=none;",
                ["Jwt:SigningKey"] = JwtSigningKey,
                ["Jwt:Issuer"] = "CampusConnect.Tests",
                ["Jwt:Audience"] = "CampusConnect.Tests.Api",
                ["SeedOptions:DemoPassword"] = TestPassword
            });

            // Added LAST so it wins. WebApplicationFactory appends this configuration source
            // after the app's own appsettings.json, which declares Issuer=CampusConnect and
            // Audience=CampusConnect.Api. Left to the JSON file, those would override the values
            // above, the token would be minted with the test issuer and validated against the
            // configured one, and every authenticated request would return 401.
        });

        builder.ConfigureServices(services =>
        {
            // Remove the SQL Server registration added by AddInfrastructureLayer. Leaving both in
            // place makes the last registration win unpredictably.
            var descriptor = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                         || (d.ServiceType.FullName?.StartsWith(
                                 "Microsoft.EntityFrameworkCore") ?? false))
                .ToList();

            foreach (var d in descriptor)
            {
                services.Remove(d);
            }

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // Serilog writes files and a MSSql sink during tests, which is slow and leaves
            // artefacts behind. Replaced with a null logger.
            services.AddLogging(logging => logging.ClearProviders());

            // The credential limiter allows 10 logins a minute, which is correct in production and
            // useless here: this suite signs in once per test case and would start failing with
            // 429 part-way through a run.
            //
            // Rather than reconfigure the limiter, the registration that creates it is removed and
            // re-added with a higher threshold. Overriding RateLimiterOptions directly is awkward
            // because the type rejects a duplicate policy name, so the whole configure delegate is
            // swapped — which also keeps the limiter genuinely wired up rather than stripping out
            // the very mechanism Phase 14 found was silently unused.
            var limiterConfigs = services
                .Where(d => d.ServiceType == typeof(IConfigureOptions<RateLimiterOptions>))
                .ToList();

            foreach (var config in limiterConfigs)
            {
                services.Remove(config);

                services.AddSingleton<IConfigureOptions<RateLimiterOptions>>(provider =>
                {
                    var inner = new ConfigureNamedOptions<RateLimiterOptions>(
                        Options.DefaultName,
                        options =>
                        {
                            options.AddFixedWindowLimiter(ApiRateLimits.Auth, limiter =>
                            {
                                limiter.PermitLimit = 5_000;
                                limiter.Window = TimeSpan.FromMinutes(1);
                                limiter.QueueLimit = 0;
                            });

                            options.AddFixedWindowLimiter(ApiRateLimits.Default, limiter =>
                            {
                                limiter.PermitLimit = 5_000;
                                limiter.Window = TimeSpan.FromMinutes(1);
                                limiter.QueueLimit = 0;
                            });
                        });

                    return inner;
                });
            }
        });
    }
}
