namespace CampusConnect.Web.Controllers.Api;

using CampusConnect.Application.Services.Analytics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

/// <summary>
/// The caller's dashboard as JSON.
/// <para>
/// Named distinctly from the MVC <c>DashboardController</c> so the two do not collide in routing.
/// Both resolve the variant from the same claims-driven service, so an API client and a browser
/// see identical numbers.
/// </para>
/// </summary>
[Route("api/dashboard")]
[Authorize(AuthenticationSchemes = JwtScheme)]
[EnableRateLimiting(ApiRateLimits.Default)]
public class DashboardApiController : ApiControllerBase
{
    internal const string JwtScheme =
        Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;

    private readonly IDashboardService _dashboard;

    public DashboardApiController(IDashboardService dashboard) => _dashboard = dashboard;

    /// <summary>KPI tiles and chart series for the authenticated caller's role.</summary>
    [HttpGet]
    // Must not use ViewReports (staff only, excludes Student) or StudentOnly (excludes everyone
    // else). Every role has a legitimate dashboard, and the switch inside decides which one —
    // so the policy only needs to confirm the caller holds some role.
    [Authorize(Policy = AppPolicies.AnyAuthenticatedUser)]
    [ProducesResponseType(typeof(ApiResponse<DashboardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var dashboard = await ResolveAsync(cancellationToken);

        return Success(dashboard);
    }

    /// <summary>
    /// Same role switch as the MVC controller. Duplicated deliberately rather than shared
    /// through a shared base: the MVC controller resolves from <c>User</c> and this one must too,
    /// and the branch is short enough that an extra indirection would obscure more than it shares.
    /// </summary>
    private Task<DashboardDto> ResolveAsync(CancellationToken cancellationToken)
    {
        // SuperAdmin first: it satisfies every other policy, so checking it later would silently
        // downgrade an administrator who also holds a narrower role.
        if (User.IsInRole(AppRoles.SuperAdmin) || User.IsInRole(AppRoles.Admin))
        {
            return _dashboard.BuildInstitutionAsync(cancellationToken);
        }

        if (User.IsInRole(AppRoles.Registrar))
        {
            return _dashboard.BuildRegistrarAsync(cancellationToken);
        }

        if (User.IsInRole(AppRoles.DepartmentAdmin))
        {
            return _dashboard.BuildDepartmentAsync(cancellationToken);
        }

        if (User.IsInRole(AppRoles.Teacher))
        {
            return _dashboard.BuildTeacherAsync(cancellationToken);
        }

        if (User.IsInRole(AppRoles.FinanceOfficer))
        {
            return _dashboard.BuildFinanceAsync(cancellationToken);
        }

        if (User.IsInRole(AppRoles.Student))
        {
            return _dashboard.BuildStudentAsync(cancellationToken);
        }

        // Authenticated but roleless. Not a 403: the account was not refused, it simply has
        // nothing to see.
        return Task.FromResult(new DashboardDto
        {
            Kind = DashboardKind.None,
            Title = "No dashboard assigned",
            ScopeNote = "This account is not linked to a staff or student role."
        });
    }
}