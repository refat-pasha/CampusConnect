using CampusConnect.Application.Common;
using CampusConnect.Domain.Common;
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
        DepartmentId = ReadGuid("department"),
        ActiveOnly = Request.Query["active"].ToString().Equals("true", StringComparison.OrdinalIgnoreCase)
    };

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