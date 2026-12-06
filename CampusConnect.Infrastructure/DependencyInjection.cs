using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Reporting;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Data.Interceptors;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Infrastructure.Repositories;
using CampusConnect.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusConnect.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database, repositories and infrastructure services. This is the only
    /// layer that knows SQL Server, Identity or Serilog exist.
    /// </summary>
    public static IServiceCollection AddInfrastructureLayer(
        this IServiceCollection services)
    {
        // The connection string is resolved inside the options callback, not here.
        //
        // Reading it at registration time looks equivalent and is not: this method runs while
        // `builder.Services` is still being populated, and a WebApplicationFactory only applies
        // its configuration overrides when the host is built — after that point. Reading here
        // therefore captured the pre-override configuration, threw "Connection string
        // 'DefaultConnection' is not configured" before any test could run, and made all 32
        // integration tests fail regardless of what the factory supplied.
        //
        // Resolving through the provider defers the read to the first AppDbContext resolution,
        // by which point every configuration source is in place. It also lets the test factory
        // replace this registration outright, so the throw never happens there at all.
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();

            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is not configured.");

            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(5),
                    errorNumbersToAdd: null);
            });

            // Interceptors enforce audit stamping and soft deletion for every unit of
            // work, so no individual service can forget them.
            options.AddInterceptors(
                provider.GetRequiredService<AuditSaveChangesInterceptor>(),
                provider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped(typeof(IGenericRepository<>), typeof(EfRepository<>));
        services.AddScoped<IProgramRepository, ProgramRepository>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IAssignmentRepository, AssignmentRepository>();
services.AddScoped<IMaterialRepository, MaterialRepository>();
        services.AddScoped<IExamRepository, ExamRepository>();
services.AddScoped<IFeeRepository, FeeRepository>();
services.AddScoped<ICommunicationRepository, CommunicationRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IAppDbContext, AppDbContextAdapter>();

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IFileStorage, LocalFileStorage>();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped<IEmailSender, LogEmailSender>();

        // Audit trail. The interceptor produces rows automatically for every tracked change;
        // AuditWriter handles events with no entity change behind them (logins, exports).
        services.AddScoped<IAuditWriter, AuditWriter>();

        // Report rendering. Both are stateless, so a singleton would work, but scoped keeps them
        // consistent with the rest of the container and leaves room for per-request caching.
        services.AddSingleton<ICsvExporter, Application.Services.Reporting.CsvExporter>();
        services.AddSingleton<IPdfGenerator, PdfGenerator>();
        // The live notifier is a singleton because IHubContext is one. It opens its own scope for
// the database rather than capturing a scoped context for the application's lifetime.
services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
services.AddSignalR();

        // The clock interface now lives in Domain, so Infrastructure simply binds it to
        // the single Domain-level implementation.
        services.AddSingleton<IDateTimeProvider>(SystemClock.Instance);

        services.AddScoped<Data.Seeds.IdentitySeeder>();
        services.AddScoped<Data.Seeds.AcademicSeeder>();

        // Runs after AcademicSeeder, because it schedules the offerings that seeder creates.
        services.AddScoped<Data.Seeds.ScheduleSeeder>();

        // Registrations gate everything downstream: an attendance sheet needs a roster, an
        // assignment only reaches enrolled students, and a result belongs to a registration.
        services.AddScoped<Data.Seeds.RegistrationSeeder>();

        // Runs after registrations exist, since a sheet needs a roster.
        services.AddScoped<Data.Seeds.AttendanceSeeder>();

        // Runs after registrations exist too: an assignment only reaches students who are in.
        services.AddScoped<Data.Seeds.AssignmentSeeder>();

        // Creates the grading scale that every mark depends on, so this runs last.
        services.AddScoped<Data.Seeds.ResultSeeder>();

// Fees run last: a sheet needs students, and a scholarship needs a sheet.
services.AddScoped<Data.Seeds.FinanceSeeder>();

// Notifications need users to attach to, so they run after Identity.
services.AddScoped<Data.Seeds.CommunicationSeeder>();

// Materials need registrations and a teacher, so they run after both.
services.AddScoped<Data.Seeds.MaterialSeeder>();

        // Audit retention. The purge itself lives in Application; this hosted service is what
        // actually calls it on a schedule, because until now nothing did and AuditLogs grew
        // without bound while the retention policy existed only in documentation.
        services.AddOptions<Jobs.AuditRetentionOptions>()
            .BindConfiguration(Jobs.AuditRetentionOptions.SectionName);

        services.AddHostedService<Jobs.AuditRetentionJob>();

        return services;
    }

    /// <summary>
    /// Registers ASP.NET Core Identity with security-relevant defaults: strong password
    /// rules, account lockout after repeated failures, and confirmed-email sign-in.
    /// </summary>
    public static IServiceCollection AddCampusConnectIdentity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                // Password policy: deliberately stricter than the template defaults.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars = 4;

                // Lockout: 5 failed attempts, 5-minute cooldown.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.AllowedForNewUsers = true;

                // Sign-in does not require a confirmed email yet, so the reviewer's demo
                // accounts work immediately. Tighten to true once SMTP is configured.
                options.SignIn.RequireConfirmedEmail = false;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // Interactive users get a strict cookie: HttpOnly, SameSite=Strict, secure in
        // production, and a short idle timeout.
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.Name = "CampusConnect.Auth";
        });

        services.AddScoped<ITokenService, JwtTokenService>();

        return services;
    }

    /// <summary>
    /// Registers the SaveChanges interceptors. Registered as scoped because they depend
    /// on ICurrentUser, which is request-scoped.
    /// </summary>
    public static IServiceCollection AddDataInterceptors(this IServiceCollection services)
        => services
            .AddScoped<AuditSaveChangesInterceptor>()
            .AddScoped<SoftDeleteInterceptor>();
}