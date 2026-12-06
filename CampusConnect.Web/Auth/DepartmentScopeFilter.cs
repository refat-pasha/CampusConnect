using CampusConnect.Application.Interfaces;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CampusConnect.Web.Auth;

/// <summary>
/// Fails the request when a departmental administrator has no department to be scoped to.
/// <para>
/// Every list screen narrows its query by <c>department_id</c> for a <c>DepartmentAdmin</c>.
/// That mapping is only safe if the claim exists: with no claim there is nothing to clamp to,
/// and the filter would degrade to "every department" — the same over-exposure the scoping was
/// added to stop. A misconfigured account is a configuration error, so it is refused rather
/// than silently widened.
/// </para>
/// <para>
/// Role and claim both come from the authenticated principal, so neither can be influenced by
/// the request. Administrators, registrars and super admins are institution-wide and are left
/// alone.
/// </para>
/// </summary>
public sealed class DepartmentScopeFilter : IAsyncActionFilter
{
    public Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;

        var institutionWide =
            user.IsInRole(AppRoles.SuperAdmin)
            || user.IsInRole(AppRoles.Admin)
            || user.IsInRole(AppRoles.Registrar);

        if (!institutionWide && user.IsInRole(AppRoles.DepartmentAdmin))
        {
            var claim = user.FindFirst(AuthClaims.DepartmentId)?.Value;

            if (!Guid.TryParse(claim, out var departmentId) || departmentId == Guid.Empty)
            {
                // AccessDenied renders a 200 page with an explanation, which is this app's
                // deliberate convention for authorization failures.
                context.Result = new RedirectResult("/Account/AccessDenied");
                return Task.CompletedTask;
            }
        }

        return next();
    }
}
