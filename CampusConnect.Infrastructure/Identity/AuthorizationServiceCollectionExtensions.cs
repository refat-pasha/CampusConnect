using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CampusConnect.Infrastructure.Identity;

public static class AuthorizationServiceCollectionExtensions
{
    /// <summary>
    /// Registers every authorization policy in one place. Each policy is a named set of
    /// permitted roles, so a controller never contains an inline role string.
    /// </summary>
    public static IServiceCollection AddCampusConnectAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            // SuperAdmin implicitly satisfies every policy below, so it is always listed
            // first in each role set.
            .AddPolicy(AppPolicies.SuperAdminOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin))

            .AddPolicy(AppPolicies.AdminOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Admin))

            .AddPolicy(AppPolicies.RegistrarOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Registrar))

            .AddPolicy(AppPolicies.FinanceOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.FinanceOfficer))

            .AddPolicy(AppPolicies.DepartmentAdminOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.DepartmentAdmin))

            .AddPolicy(AppPolicies.TeacherOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Teacher))

            .AddPolicy(AppPolicies.StudentOnly, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Student))

            .AddPolicy(AppPolicies.AcademicStaff, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Admin, AppRoles.Registrar, AppRoles.DepartmentAdmin))

            .AddPolicy(AppPolicies.ManageUsers, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Admin))

            .AddPolicy(AppPolicies.ViewAudit, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Admin, AppRoles.Registrar))

            .AddPolicy(AppPolicies.ManageFees, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.FinanceOfficer))

            // Results are published by the registrar only. Teachers enter marks but cannot
            // make them visible, which is the separation of duties a real registrar needs.
            .AddPolicy(AppPolicies.PublishResults, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Registrar))

            .AddPolicy(AppPolicies.ManageSchedule, policy =>
                policy.RequireRole(AppRoles.SuperAdmin, AppRoles.Admin, AppRoles.Registrar, AppRoles.DepartmentAdmin))

            .AddPolicy(AppPolicies.ViewReports, policy =>
                policy.RequireRole(
                    AppRoles.SuperAdmin,
                    AppRoles.Admin,
                    AppRoles.Registrar,
                    AppRoles.DepartmentAdmin,
                    AppRoles.Teacher,
                    AppRoles.FinanceOfficer))

            // Every role. Enumerated explicitly rather than using an assertion, so a role added
            // in AppRoles without a matching entry here fails the RoleAndPolicyTests coverage
            // check instead of silently becoming unable to reach role-scoped endpoints.
            .AddPolicy(AppPolicies.AnyAuthenticatedUser, policy =>
                policy.RequireRole(
                    AppRoles.SuperAdmin,
                    AppRoles.Admin,
                    AppRoles.Registrar,
                    AppRoles.DepartmentAdmin,
                    AppRoles.Teacher,
                    AppRoles.FinanceOfficer,
                    AppRoles.Student));

        return services;
    }
}