namespace CampusConnect.Tests.Unit.Identity;

using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Data.Seeds;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Regression guard for the role/demo-user seeding split.
/// <para>
/// Role creation originally lived inside <c>SeedAsync</c>, which Program.cs only called when a
/// demo password was configured. A fresh Production database therefore ended up with reference
/// data but <em>no roles at all</em> — nothing to assign real accounts to. These tests pin the
/// fixed contract: roles are always ensured, demo users only when a password is supplied.
/// </para>
/// </summary>
public class IdentitySeederTests
{
    /// <summary>
    /// Builds the seeder through the DI container rather than hand-constructing the Identity
    /// managers. <c>AddIdentityCore</c> wires the stores, validators and managers exactly as
    /// production does, so the test exercises the real object graph instead of an approximation of
    /// it, and the in-memory provider keeps SQL Server out of the unit suite.
    /// </summary>
    private static (IdentitySeeder Seeder, AppDbContext Db) NewSeeder()
    {
        var services = new ServiceCollection();

        var databaseName = $"seeder-{Guid.NewGuid()}";

        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
        services.AddLogging();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager();

        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        var provider = services.BuildServiceProvider();

        using (var scope = provider.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .Database.EnsureCreated();
        }

        var context = provider.GetRequiredService<AppDbContext>();
        var seeder = new IdentitySeeder(
            provider.GetRequiredService<RoleManager<ApplicationRole>>(),
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            NullLogger<IdentitySeeder>.Instance);

        return (seeder, context);
    }

    /// <summary>
    /// The behaviour that was broken: roles must exist after role seeding alone, with no demo
    /// password anywhere in the call. This is the exact scenario that used to leave a Production
    /// database with nothing to assign permissions to.
    /// </summary>
    [Fact]
    public async Task SeedRolesAsync_WithoutAnyDemoPassword_ShouldStillCreateEveryRole()
    {
        var (seeder, db) = NewSeeder();

        await using (db)
        {
            await seeder.SeedRolesAsync();

            var roles = db.Set<ApplicationRole>();

            foreach (var role in AppRoles.All)
            {
                (await roles.AnyAsync(r => r.Name == role))
                    .Should().BeTrue($"'{role}' must exist so real accounts can be assigned to it");
            }

            (await roles.CountAsync()).Should().Be(AppRoles.All.Count);
        }
    }

    /// <summary>
    /// The complementary guarantee: role seeding must not create accounts. Otherwise enabling
    /// seeding in Production to obtain roles would silently create demo users too.
    /// </summary>
    [Fact]
    public async Task SeedRolesAsync_ShouldNotCreateAnyUsers()
    {
        var (seeder, db) = NewSeeder();

        await using (db)
        {
            await seeder.SeedRolesAsync();

            (await db.Set<ApplicationUser>().CountAsync()).Should().Be(0);
        }
    }

    /// <summary>
    /// Idempotency: the seeder runs on every startup, so a second pass must not fail on roles that
    /// already exist.
    /// </summary>
    [Fact]
    public async Task SeedRolesAsync_ShouldBeIdempotent()
    {
        var (seeder, db) = NewSeeder();

        await using (db)
        {
            await seeder.SeedRolesAsync();
            await seeder.SeedRolesAsync();

            (await db.Set<ApplicationRole>().CountAsync()).Should().Be(AppRoles.All.Count);
        }
    }

    /// <summary>Roles and demo accounts must not drift apart as either catalogue changes.</summary>
    [Fact]
    public void DemoAccounts_ShouldCoverEveryRoleExactlyOnce()
    {
        DemoAccounts.All.Should().HaveCount(AppRoles.All.Count);
        DemoAccounts.All.Select(a => a.Role).Should().BeEquivalentTo(AppRoles.All);
        DemoAccounts.All.Select(a => a.Email).Should().OnlyHaveUniqueItems();
        DemoAccounts.All.Should().OnlyContain(a => a.Email.EndsWith("@campusconnect.test"));
    }
}