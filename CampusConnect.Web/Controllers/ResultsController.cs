namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Exams;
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