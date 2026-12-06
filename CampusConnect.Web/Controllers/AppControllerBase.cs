using CampusConnect.Application.Common;
using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Shared MVC plumbing for the academic CRUD screens: paging, sorting, flash messages and
/// consistent handling of a failed <see cref="Result{T}"/>. Keeps every controller thin.
/// </summary>
public abstract class AppControllerBase : Controller
{
    /// <summary>Copies paging/sorting/filter values from the query string.</summary>
    protected ListQuery BuildQuery() => new()
    {
        PageNumber = ReadInt("page", 1),
        PageSize = ReadInt("size", 25),
        Search = Request.Query["search"].ToString(),
        SortBy = Request.Query["sort"].ToString(),
        SortDirection = Request.Query["dir"].ToString().Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? SortDirection.Ascending
            : SortDirection.Descending,
        DepartmentId = ScopedDepartmentId(),
        ActiveOnly = Request.Query["active"].ToString().Equals("true", StringComparison.OrdinalIgnoreCase)
    };

    /// <summary>
    /// The department filter, clamped to the caller's own department when they hold only
    /// <c>DepartmentAdmin</c>.
    /// <para>
    /// The <c>department_id</c> claim was issued and then ignored everywhere except the
    /// dashboard, so a department administrator could open the student or teacher list, drop
    /// the <c>?department=</c> parameter and read every record in the institution — including
    /// students' phone numbers and guardians' contact details. The scope is now applied
    /// server-side and the query string can only narrow it further, never widen it.
    /// </para>
    /// <para>
    /// Administrators, registrars and super admins are not departmental, so their filter
    /// stays whatever they asked for.
    /// </para>
    /// </summary>
    private Guid? ScopedDepartmentId()
    {
        var requested = ReadGuid("department");

        var isInstitutionWide =
            User.IsInRole(AppRoles.SuperAdmin)
            || User.IsInRole(AppRoles.Admin)
            || User.IsInRole(AppRoles.Registrar);

        if (isInstitutionWide || !User.IsInRole(AppRoles.DepartmentAdmin))
        {
            return requested;
        }

        var claim = User.FindFirst(AuthClaims.DepartmentId)?.Value;

        if (!Guid.TryParse(claim, out var ownDepartment) || ownDepartment == Guid.Empty)
        {
            // A DepartmentAdmin without a department claim is a configuration error. Rather
            // than silently widening to "every department" — the unsafe fallback this method
            // exists to prevent — the request is failed by DepartmentScopeFilter, which runs
            // before the action. Returning Guid.Empty here is never reached in that case.
            return Guid.Empty;
        }

        return ownDepartment;
    }

    /// <summary>Generates a URL preserving the current filters, changing one page value.</summary>
    protected string PageUrl(int pageNumber)
    {
        var query = Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString());

        query["page"] = pageNumber.ToString();

        return $"{Request.Path}?{string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"))}";
    }

    private int ReadInt(string key, int fallback)
        => int.TryParse(Request.Query[key], out var value) ? value : fallback;

    private Guid? ReadGuid(string key)
        => Guid.TryParse(Request.Query[key], out var value) && value != Guid.Empty ? value : null;

    /// <summary>Reports a failed result to the user and keeps them on the same page.</summary>
    protected IActionResult HandleFailure<T>(Result<T> result, string returnUrl)
    {
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return Redirect(returnUrl);
        }

        return Redirect(returnUrl);
    }
}