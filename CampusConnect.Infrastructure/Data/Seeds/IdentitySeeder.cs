using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Infrastructure.Data.Seeds;

/// <summary>
/// Seeds the seven roles and one demo account per role. Runs only in Development, and the
/// demo passwords come from configuration rather than being hardcoded in source.
/// </summary>
public sealed class IdentitySeeder(
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    ILogger<IdentitySeeder> logger)
{
    /// <summary>
    /// Creates any missing roles. Idempotent: safe to run on every startup. Separated from
    /// <see cref="SeedAsync"/> because roles are needed by any database that will hold real
    /// accounts, whereas demo users are Development-only and gated on a password.
    /// </summary>
    public async Task SeedRolesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new ApplicationRole(role));
                EnsureSucceeded(result, $"create role '{role}'");
            }
        }

        logger.LogInformation("Ensured {Count} authorization roles exist", AppRoles.All.Count);
    }

    /// <summary>
    /// Creates the demo accounts for each role. Requires a password, so a Production database
    /// cannot end up with accounts that all share one known credential. Call
    /// <see cref="SeedRolesAsync"/> first — this method does not create roles.
    /// </summary>
    public async Task SeedAsync(
        string demoPassword,
        bool includeDemoUsers,
        CancellationToken cancellationToken = default)
    {
        await SeedRolesAsync(cancellationToken);

        if (!includeDemoUsers)
        {
            return;
        }

        foreach (var (role, email, fullName) in DemoAccounts.All)
        {
            await EnsureDemoUserAsync(role, email, fullName, demoPassword, cancellationToken);
        }
    }

    private async Task EnsureDemoUserAsync(
        string role,
        string email,
        string fullName,
        string password,
        CancellationToken cancellationToken)
    {
        var existing = await userManager.FindByEmailAsync(email);

        if (existing is not null)
        {
            // The role assignment is re-applied so adding a new role to the seed does not
            // require dropping the database.
            if (!await userManager.IsInRoleAsync(existing, role))
            {
                EnsureSucceeded(await userManager.AddToRoleAsync(existing, role), $"add role '{role}' to {email}");
            }

            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsDemoAccount = true,
            IsActive = true
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), $"create user {email}");
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role), $"add role '{role}' to {email}");

        logger.LogWarning(
            "Seeded DEMO account {Email} with role {Role}. Development only.", email, role);
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errors = string.Join("; ", result.Errors.Select(e => $"{e.Code}: {e.Description}"));
        throw new InvalidOperationException($"Failed to {operation}. {errors}");
    }
}

/// <summary>Demo identities. Passwords are supplied by configuration, never stored here.</summary>
public static class DemoAccounts
{
    public static readonly IReadOnlyList<(string Role, string Email, string FullName)> All =
    [
        (AppRoles.SuperAdmin, "superadmin@campusconnect.test", "Super Administrator"),
        (AppRoles.Admin, "admin@campusconnect.test", "System Administrator"),
        (AppRoles.Registrar, "registrar@campusconnect.test", "Registrar"),
        (AppRoles.DepartmentAdmin, "deptadmin@campusconnect.test", "Department Administrator"),
        (AppRoles.Teacher, "teacher@campusconnect.test", "Sample Teacher"),
        (AppRoles.Student, "student@campusconnect.test", "Sample Student"),
        (AppRoles.FinanceOfficer, "finance@campusconnect.test", "Finance Officer")
    ];
}