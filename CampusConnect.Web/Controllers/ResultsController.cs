namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Exams;
using CampusConnect.Application.Services.Reporting;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Student-facing results: the published transcript and the exam timetable.
/// </summary>
/// <remarks>
/// Both resolve the acting student from claims, never from the route, so a student cannot
/// read another student's transcript by editing a query string.
/// </remarks>
[Authorize(Policy = AppPolicies.StudentOnly)]
public class ResultsController : AppControllerBase
{
    private readonly IResultService _resultService;
    private readonly IExamService _examService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ResultsController> _logger;

    public ResultsController(
        IResultService resultService,
        IExamService examService,
        ICurrentUser currentUser,
        ILogger<ResultsController> logger)
    {
        _resultService = resultService;
        _examService = examService;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>The student's transcript.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "My results";

        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet. Please sign in again or contact the registrar.";

            return View(new TranscriptDto());
        }

        var transcript = await _resultService.GetTranscriptAsync(studentId, cancellationToken);

        if (transcript is null)
        {
            _logger.LogWarning("No student record found for {StudentId}.", studentId);
            return View(new TranscriptDto());
        }

        return View(transcript);
    }

    /// <summary>
    /// Downloads the student's transcript as a PDF.
    /// <para>
    /// The student id comes from the principal, never from the route, so this cannot be pointed
    /// at another student's record. Serving it as an attachment also keeps the browser from
    /// rendering it inline in the app's origin.
    /// </para>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> TranscriptPdf(
        [FromServices] IReportService reports,
        CancellationToken cancellationToken)
    {
        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet. Please sign in again or contact the registrar.";

            return RedirectToAction(nameof(Index));
        }

        var file = await reports.TranscriptAsync(studentId, cancellationToken);

        if (file is null)
        {
            TempData["ErrorMessage"] = "There is no transcript to export yet.";

            return RedirectToAction(nameof(Index));
        }

        // Content-Type is fixed here rather than taken from the request or the database.
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>The student's published exam timetable.</summary>
    [HttpGet]
    public async Task<IActionResult> Exams(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Exam timetable";

        if (_currentUser.StudentId is not { } studentId)
        {
            return View(new StudentExamListDto());
        }

        return View(await _examService.GetStudentExamsAsync(studentId, cancellationToken));
    }
}