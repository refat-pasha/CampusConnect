namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.Services.Analytics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Analytics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// The single entry point for every role's dashboard.
/// <para>
/// There is deliberately no action per role and no role in the route. A user-supplied target
/// such as <c>/Dashboard/Finance</c> would be an open redirect into whichever scope they guessed,
/// so the role is resolved from the authenticated principal and the named policies decide what
/// the action is allowed to build.
/// </para>
/// </summary>
[Authorize]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard) => _dashboard = dashboard;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await ResolveAsync(cancellationToken);

        ViewData["Title"] = model.Dashboard.Title;

        return View(model);
    }

    /// <summary>
    /// Picks the dashboard the signed-in user is entitled to. Order matters: SuperAdmin is
    /// checked first because it satisfies every other policy, so an administrator who also holds
    /// a narrower role still sees the full institutional view rather than being silently
    /// downgraded to their secondary role.
    /// </summary>
    private async Task<DashboardViewModel> ResolveAsync(CancellationToken cancellationToken)
    {
        // The service itself derives scope from ICurrentUser claims, so choosing a builder here
        // cannot widen what the user sees — only which set of widgets is assembled.
        if (User.IsInRole(AppRoles.SuperAdmin) || User.IsInRole(AppRoles.Admin))
        {
            return Wrap(await _dashboard.BuildInstitutionAsync(cancellationToken));
        }

        if (User.IsInRole(AppRoles.Registrar))
        {
            return Wrap(await _dashboard.BuildRegistrarAsync(cancellationToken));
        }

        if (User.IsInRole(AppRoles.DepartmentAdmin))
        {
            return Wrap(await _dashboard.BuildDepartmentAsync(cancellationToken));
        }

        if (User.IsInRole(AppRoles.Teacher))
        {
            return Wrap(await _dashboard.BuildTeacherAsync(cancellationToken));
        }

        if (User.IsInRole(AppRoles.FinanceOfficer))
        {
            return Wrap(await _dashboard.BuildFinanceAsync(cancellationToken));
        }

        if (User.IsInRole(AppRoles.Student))
        {
            return Wrap(await _dashboard.BuildStudentAsync(cancellationToken));
        }

        // Authenticated but roleless. Not an authorization failure — the account simply has
        // nothing to see, and AccessDenied would wrongly suggest they had been refused.
        return Wrap(new DashboardDto
        {
            Kind = DashboardKind.None,
            Title = "No dashboard assigned",
            ScopeNote = "Your account is not linked to a staff or student role yet. " +
                        "Ask an administrator to assign one."
        });
    }

    /// <summary>
    /// Projects the service DTO into the shape the view renders. Kept separate so the view
    /// never has to reach back into the application layer for formatting decisions.
    /// </summary>
    private static DashboardViewModel Wrap(DashboardDto dashboard)
        => new() { Dashboard = dashboard };
}