using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using CampusConnect.Application;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Options;
using CampusConnect.Infrastructure;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Data.Seeds;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Infrastructure.Hubs;
using CampusConnect.Web.Auth;
using CampusConnect.Web.Contracts;
using CampusConnect.Web.Middleware;
using CampusConnect.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// Partition key for the credential rate limiter. A local function here, before any type
// declaration below, because top-level statements must all precede them.
//
// Falls back to a single shared bucket when the connection has no remote address (in-process
// tests, or a proxy that strips it). Those callers then share one budget rather than each
// getting a fresh one, which is the safe direction for a guess-throttle.
static string RateLimitPartitionKey(HttpContext context)
    => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

// A single Serilog instance is built up-front and handed to the host, so startup
// messages, EF Core queries and HTTP requests all share one configuration.
Log.Logger = SerilogConfiguration.CreateLogger(builder.Configuration, builder.Environment);
Log.Logger.Information("CampusConnect starting in {Environment}", builder.Environment.EnvironmentName);

try
{
    builder.Host.UseSerilog(Log.Logger);

    // ---- Layered dependency injection -------------------------------------
    builder.Services.AddApplicationLayer(builder.Configuration);
    builder.Services.AddInfrastructureLayer();
    builder.Services.AddDataInterceptors();

    // ---- Authentication & authorization ----------------------------------
    // Order matters: Identity configures the cookie schemes, then JwtBearer is added
    // for the API, then named policies are registered.
    builder.Services.AddCampusConnectIdentity(builder.Configuration);
    builder.Services.AddCampusConnectAuthorization();

    builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

    // Bound from IConfiguration rather than read once from builder.Configuration here.
    // A WebApplicationFactory supplies its overrides through a configuration callback that runs
    // AFTER this line, so reading builder.Configuration directly captures the pre-override values
    // — the token would be minted with the test issuer and validated against the configured one,
    // and every authenticated request would return 401.
    //
    // Validation reads the same IOptions instance the token service uses, so the two can never
    // disagree about the issuer, audience or key.
    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
        {
            var settings = jwt.Value;

            bearer.MapInboundClaims = true;

            bearer.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = settings.Issuer,
                ValidateAudience = true,
                ValidAudience = settings.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(settings.ResolveSigningKey())),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = ClaimTypes.Name,
                RoleClaimType = ClaimTypes.Role
            };
        });

    builder.Services
        .AddAuthentication(IdentityConstants.ApplicationScheme)
        .AddJwtBearer();

    // ---- Web layer --------------------------------------------------------
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, CurrentUser>();
    builder.Services.AddScoped<IRequestContext, RequestContext>();

    // Adds student_id / teacher_id / department_id to every authenticated principal, for
    // both the cookie and JWT schemes. Without this, the cookie flow would never carry the
    // scope claims and ownership could not be resolved from the principal.
    builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation,
        ScopeClaimsTransformation>();

    // Throttles credential endpoints so password guessing cannot be automated freely.
    builder.Services.AddRateLimiter(options =>
    {
        // Partitioned by client address rather than one global counter.
        //
        // A shared counter has two failure modes that both matter here: one attacker spending
        // the budget locks every user out of signing in, and a legitimate busy period exhausts
        // it for everyone. Per-address means one host's guesses only exhaust its own window.
        options.AddPolicy(ApiRateLimits.Auth, httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                RateLimitPartitionKey(httpContext),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

        // A general ceiling for everything else under /api. Without this the "auth" limiter
        // above was registered but never referenced by any endpoint, so it applied to nothing:
        // the pipeline called UseRateLimiter() with no policy named, and no endpoint opted in.
        options.AddFixedWindowLimiter(ApiRateLimits.Default, limiter =>
        {
            limiter.PermitLimit = 120;
            limiter.Window = TimeSpan.FromMinutes(1);
            limiter.QueueLimit = 0;
        });

        // A 429 with an RFC 6585 Retry-After. Without the header a well-behaved client cannot
            // back off intelligently and will keep retrying into the limit.
            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    && retryAfter is TimeSpan wait)
                {
                    response.Headers.RetryAfter =
                        ((int)wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await Task.CompletedTask;
            };
    });

    builder.Services.AddControllersWithViews(options =>
    {
        // API controllers opt into JWT explicitly; MVC actions use the Identity cookie.

        // Refuses a departmental administrator whose account carries no department claim,
        // instead of letting the list screens fall back to showing every department.
        options.Filters.Add<CampusConnect.Web.Auth.DepartmentScopeFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Funnels model-binding failures into the same { success, message, data, errors }
        // envelope every other API response uses. The default is RFC 7807 ProblemDetails,
        // which would force clients to write a second parser just for validation errors.
        options.InvalidModelStateResponseFactory = ApiValidation.InvalidModelStateResponseFactory();
    });
    builder.Services.AddRazorPages();

    // Swagger is available for API development and disabled in production.
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "CampusConnect API",
            Version = "v1",
            Description = "University ERP and Student Portal API"
        });

        // Lets a reviewer call protected endpoints straight from the Swagger UI.
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter the JWT returned by POST /api/auth/login."
        });

        // Applies the bearer scheme to every endpoint in the document, so a reviewer can call a
        // protected endpoint straight from the Swagger UI without pasting a header each time.
        //
        // The reference is resolved against the document being generated. Building it without a
        // host document makes Microsoft.OpenApi drop the entry during serialization, producing
        // "security": [{}] instead of [ {"Bearer": []} ] — the Authorize button then appears but
        // attaches no token, and every call 401s. That failure is silent: the document still
        // validates. See OpenAPI.NET issue #2801.
        options.AddSecurityRequirement(document =>
        {
            var requirement = new OpenApiSecurityRequirement();

            requirement.Add(new OpenApiSecuritySchemeReference("Bearer", document), []);

            return requirement;
        });
    });

    var app = builder.Build();

    // ---- Verify the database is reachable before serving traffic -----------
    using (var scope = app.Services.CreateScope())
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            if (await db.Database.CanConnectAsync())
            {
                var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
                logger.LogInformation(
                    pending.Count == 0
                        ? "Database connection OK. No pending migrations."
                        : "Database connection OK. Pending migrations: {Migrations}",
                    string.Join(", ", pending));
            }
            else
            {
                logger.LogWarning("Database is not reachable. Check the DefaultConnection string.");
            }
        }
        catch (Exception ex)
        {
            // Startup must not crash on an unreachable database; /health reports the real state.
            logger.LogError(ex, "Database connectivity check failed.");
        }

        // ---- Migrations and seeding -------------------------------------------
        // Both are opt-in. Development gets them by default; every other environment must ask
        // for them explicitly, because applying migrations at startup is a destructive capability
        // and seeding writes demo accounts with a shared password. A container therefore has to
        // set Startup__ApplyMigrations / SeedOptions__Enabled, which is done in docker-compose.yml.
        var applyMigrations = builder.Configuration.GetValue("Startup:ApplyMigrations", false);
        var seedEnabled = builder.Configuration.GetValue("SeedOptions:Enabled",
            app.Environment.IsDevelopment());

        if (applyMigrations)
        {
            try
            {
                // Retries because a compose stack starts the app and SQL Server together; the
                // first request can arrive before the database is listening.
                for (var attempt = 1; attempt <= 10; attempt++)
                {
                    if (await db.Database.CanConnectAsync())
                    {
                        break;
                    }

                    logger.LogWarning(
                        "Database not reachable (attempt {Attempt}/10). Retrying in 3s.",
                        attempt);

                    await Task.Delay(TimeSpan.FromSeconds(3));
                }

                if (await db.Database.CanConnectAsync())
                {
                    logger.LogInformation("Applying pending migrations.");

                    await db.Database.MigrateAsync();

                    logger.LogInformation("Migrations applied.");
                }
                else
                {
                    logger.LogError(
                        "Database never became reachable; migrations were not applied.");
                }
            }
            catch (Exception ex)
            {
                // Logged rather than thrown: /health reports the real state, and a crash loop
                // would hide the cause behind a container restart.
                logger.LogError(ex, "Applying migrations failed.");
            }
        }

        if (seedEnabled)
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
            var demoPassword = builder.Configuration["SeedOptions:DemoPassword"];

            // Roles first, and independently of any password. A Production database still needs
            // the seven roles to exist before real accounts can be assigned to them; only the demo
            // users require a shared password, and those stay Development-only.
            await seeder.SeedRolesAsync();

            if (string.IsNullOrWhiteSpace(demoPassword))
            {
                logger.LogWarning(
                    "SeedOptions:DemoPassword is not configured; demo accounts will be skipped. "
                    + "Roles were still created.");
            }
            else
            {
                await seeder.SeedAsync(demoPassword, includeDemoUsers: true);
            }

            // Academic master data. Runs after identities so a student or teacher record
            // can later be linked to the matching login.
            // Academic master data must exist before identities can be linked to it.
            var academicSeeder = scope.ServiceProvider.GetRequiredService<AcademicSeeder>();
            await academicSeeder.SeedAsync();

            // Timetable data. Depends on the offerings and rooms created above, so it runs last.
            var scheduleSeeder = scope.ServiceProvider.GetRequiredService<ScheduleSeeder>();
            await scheduleSeeder.SeedAsync();

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            // The demo identities need their academic records linked, otherwise the student
            // login cannot resolve a StudentId from claims and cannot register at all.
            var studentUser = await userManager.FindByEmailAsync("student@campusconnect.test");
            if (studentUser is not null)
            {
                var demoStudent = await db.Students
                    .Where(s => s.Email == "student@campusconnect.test")
                    .Select(s => (Guid?)s.Id)
                    .FirstOrDefaultAsync(CancellationToken.None);

                if (demoStudent is not null)
                {
                    studentUser.StudentId = demoStudent;
                    await userManager.UpdateAsync(studentUser);
                }
            }

            var teacherUser = await userManager.FindByEmailAsync("teacher@campusconnect.test");
            if (teacherUser is not null)
            {
                var demoTeacher = await db.Teachers
                    .Where(t => t.Email == "teacher@campusconnect.test")
                    .Select(t => (Guid?)t.Id)
                    .FirstOrDefaultAsync(CancellationToken.None);

                if (demoTeacher is not null)
                {
                    teacherUser.TeacherId = demoTeacher;
                    await userManager.UpdateAsync(teacherUser);
                }
            }

            // Department-scoped roles read their scope from a claim as well.
            var deptAdminUser = await userManager.FindByEmailAsync("deptadmin@campusconnect.test");
            if (deptAdminUser is not null)
            {
                var cseId = await db.Departments
                    .Where(d => d.Code == "CSE")
                    .Select(d => (Guid?)d.Id)
                    .FirstOrDefaultAsync(CancellationToken.None);

                if (cseId is not null)
                {
                    deptAdminUser.DepartmentId = cseId;
                    await userManager.UpdateAsync(deptAdminUser);
                }
            }

            // Registrations come first: an attendance sheet needs a roster, an assignment only
            // reaches enrolled students, and a result belongs to a registration. Without this
            // seeder every seeder below it silently produces nothing on a fresh clone.
            var registrationSeeder = scope.ServiceProvider.GetRequiredService<RegistrationSeeder>();
            await registrationSeeder.SeedAsync();

            // Attendance needs a roster, so it can only follow registrations.
            var attendanceSeeder = scope.ServiceProvider.GetRequiredService<AttendanceSeeder>();
            await attendanceSeeder.SeedAsync();

            // Assignments also depend on registrations.
            var assignmentSeeder = scope.ServiceProvider.GetRequiredService<AssignmentSeeder>();
            await assignmentSeeder.SeedAsync();

            // Results need registrations and the grade scale, which this seeder creates.
            var resultSeeder = scope.ServiceProvider.GetRequiredService<ResultSeeder>();
            await resultSeeder.SeedAsync();

            // Fees run last: sheets need students, and the bursary award needs a sheet.
            var financeSeeder = scope.ServiceProvider.GetRequiredService<FinanceSeeder>();
            await financeSeeder.SeedAsync();

            // Notifications and notices need demo accounts to address.
            var communicationSeeder = scope.ServiceProvider.GetRequiredService<CommunicationSeeder>();
            await communicationSeeder.SeedAsync();

            // Materials need enrolled students and a section teacher.
            var materialSeeder = scope.ServiceProvider.GetRequiredService<MaterialSeeder>();
            await materialSeeder.SeedAsync();
        }
    }

    // ---- HTTP pipeline ----------------------------------------------------
    // Order matters: correlation id first so every later log line is traceable.
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate =
                "{RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

            // Suppress per-request logs for static assets to keep the log readable.
            options.GetLevel = (httpContext, _, exception) =>
                exception is not null ? LogEventLevel.Error
                : httpContext.Request.Path.StartsWithSegments("/lib")
                    ? LogEventLevel.Debug
                    : LogEventLevel.Information;
        });

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "CampusConnect API v1");
            options.DocumentTitle = "CampusConnect API";
        });
    }
    else
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseRouting();
    app.UseRateLimiter();

    // UseAuthentication must come before UseAuthorization, otherwise the principal is
    // never populated and every [Authorize] check fails open.
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{Action=Index}/{id?}");

    // The notification hub is mapped after authentication so the [Authorize] attribute on the
    // hub resolves an identity; an anonymous connection would join no group and receive nothing.
    app.MapHub<NotificationHub>("/hubs/notifications");

    app.MapRazorPages();

    // Liveness probe: proves the process is up without depending on the database.
    app.MapGet("/health", () => Results.Ok(new
    {
        status = "Healthy",
        application = "CampusConnect",
        timestamp = DateTime.UtcNow
    })).WithTags("Health");

    Log.Information("CampusConnect started successfully");

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "CampusConnect terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Exposed so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;

