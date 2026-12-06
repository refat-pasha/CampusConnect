namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Exams;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Registrar result publication — reachable independently of the teacher mark-entry grid.
/// </summary>
/// <remarks>
/// Publication previously lived only on a teacher's mark grid, which is owner-scoped and
/// refuses to load for anyone but that section's teacher. The role whose entire job is
/// publishing results therefore had no reachable publish button of its own. This controller
/// closes that gap; the student-facing <see cref="ResultsController"/> stays separately
/// policy-gated so a student can never land here.
/// </remarks>
[Authorize(Policy = AppPolicies.PublishResults)]
public class ResultPublicationController : AppControllerBase
{
    private readonly IResultService _resultService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ResultPublicationController> _logger;

    public ResultPublicationController(
        IResultService resultService,
        ICurrentUser currentUser,
        ILogger<ResultPublicationController> logger)
    {
        _resultService = resultService;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>Every section with results, and how many are awaiting publication.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Result publication";

        var rows = await _resultService.GetPublicationQueueAsync(cancellationToken);
        var pending = rows.Count(r => r.PendingCount > 0);

        ViewData["PendingSections"] = pending;

        return View(rows);
    }

    /// <summary>
    /// Publishes one section. Delegates to the same service path the teacher grid uses, so the
    /// two entry points release results and notify students identically.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(Guid offeringId, CancellationToken cancellationToken)
    {
        var result = await _resultService.PublishSectionAsync(
            offeringId, _currentUser.UserId ?? Guid.Empty, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"{result.Value} result(s) published and released to students."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}