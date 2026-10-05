namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Reporting;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// The audit trail viewer, its CSV export, and the retention purge.
/// <para>
/// Gated by the <c>ViewAudit</c> policy (SuperAdmin, Admin, Registrar). The retention purge is
/// further restricted to SuperAdmin: it is the only operation in the application that destroys
/// evidence, so the bar is deliberately higher than merely reading the trail.
/// </para>
/// </summary>
[Authorize(Policy = AppPolicies.ViewAudit)]
public class AuditController : Controller
{
    private readonly IAuditService _audit;

    public AuditController(IAuditService audit) => _audit = audit;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Audit log";

        var query = BuildQuery();

        // Sequential: one scoped DbContext per request cannot serve concurrent queries.
        var page = await _audit.GetPagedAsync(query, cancellationToken);
        var counts = await _audit.GetActionCountsAsync(query, cancellationToken);

        return View(new AuditListViewModel
        {
            Items = page.Items,
            TotalCount = page.TotalCount,
            PageNumber = page.PageNumber,
            TotalPages = page.TotalPages,
            Search = Request.Query["search"].ToString(),
            ActiveActions = query.Actions ?? [],
            Counts = counts,
            CorrelationId = Request.Query["correlation"].ToString(),
            EntityName = Request.Query["entity"].ToString()
        });
    }

    /// <summary>
    /// Streams the matching rows as CSV. Reuses <see cref="BuildQuery"/> so the export honours
    /// exactly the filters shown on screen — an export that silently ignored the active filter
    /// would be how an auditor concludes they had seen everything when they had not.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExportCsv(CancellationToken cancellationToken)
    {
        var bytes = await _audit.ExportCsvAsync(BuildQuery(), cancellationToken);

        // Date-stamped so two exports of the same filter are distinguishable in a downloads
        // folder, and so a retained export can be tied to the period it covers.
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

        return File(bytes, "text/csv; charset=utf-8", $"audit-log-{stamp}.csv");
    }

    /// <summary>
    /// Deletes audit rows beyond the retention window.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AppPolicies.SuperAdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purge(int days, CancellationToken cancellationToken)
    {
        // Read from the form rather than the query string: this is a destructive, irreversible
        // action, so it must not be reachable by a crafted GET link or a prefetch.
        var result = await _audit.PurgeOlderThanAsync(days, cancellationToken);

        TempData[result.Removed > 0 ? "StatusMessage" : "ErrorMessage"] = result.Removed > 0
            ? $"Removed {result.Removed:N0} audit row(s) older than {result.Cutoff:yyyy-MM-dd}."
            : "No audit rows were old enough to remove.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Translates the query string into a typed filter. Action names are parsed against the enum
    /// and unrecognised values are dropped, so a hand-edited URL cannot throw inside the query.
    /// </summary>
    private AuditQuery BuildQuery()
    {
        // StringValues elements are nullable strings. Unrecognised action names are dropped rather
        // than cast, so a hand-edited URL cannot throw inside the query.
        var actions = Request.Query["action"]
            .Select(v => v?.ToString())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => Enum.TryParse<AuditAction>(name!, ignoreCase: true, out var parsed)
                ? parsed
                : (AuditAction?)null)
            .Where(a => a is not null)
            .Select(a => a!.Value)
            .ToList();

        return new AuditQuery
        {
            PageNumber = ReadInt("page", 1),
            PageSize = ReadInt("size", 25),
            Search = Request.Query["search"].ToString(),
            SortBy = Request.Query["sort"].ToString(),
            Actions = actions.Count > 0 ? actions : null,
            EntityName = NullIfBlank(Request.Query["entity"].ToString()),
            CorrelationId = NullIfBlank(Request.Query["correlation"].ToString())
        };
    }

    private int ReadInt(string key, int fallback)
        => int.TryParse(Request.Query[key], out var value) && value > 0 ? value : fallback;

    private static string? NullIfBlank(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}