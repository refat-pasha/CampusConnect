namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Exams;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Exams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Exam scheduling and mark entry for teachers, plus registrar publication.
/// </summary>
/// <remarks>
/// Three distinct policies matching three distinct jobs: a teacher schedules their own exams,
/// a teacher enters marks, and only the registrar publishes them. That last separation is
/// what makes <see cref="AppPolicies.PublishResults"/> meaningful — a teacher who can mark
/// and publish would make the role pointless.
/// </remarks>
public class ExamsController : AppControllerBase
{
    private readonly IExamService _examService;
    private readonly IResultService _resultService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ExamsController> _logger;

    public ExamsController(
        IExamService examService,
        IResultService resultService,
        ICurrentUser currentUser,
        ILogger<ExamsController> logger)
    {
        _examService = examService;
        _resultService = resultService;
        _currentUser = currentUser;
        _logger = logger;
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Exams";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return View(new List<ExamDto>());
        }

        return View(await _examService.GetTeacherExamsAsync(teacherId, cancellationToken));
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Form(Guid? id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = id is null ? "Schedule exam" : "Edit exam";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        var options = await _examService.GetOptionsAsync(teacherId, cancellationToken);
        var model = new ExamFormViewModel { Options = options, Form = new ExamFormDto() };

        if (id is { } examId)
        {
            var existing = (await _examService.GetTeacherExamsAsync(teacherId, cancellationToken))
                .FirstOrDefault(e => e.Id == examId);

            if (existing is null)
            {
                TempData["ErrorMessage"] = "That exam was not found.";
                return RedirectToAction(nameof(Index));
            }

            model.Form = new ExamFormDto
            {
                Id = existing.Id,
                OfferingId = existing.OfferingId,
                Title = existing.Title,
                ExamType = existing.ExamType,
                StartsAt = existing.StartsAt,
                EndsAt = existing.EndsAt,
                Status = existing.Status,
                RequiresAttendanceEligibility = existing.RequiresAttendanceEligibility
            };
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Save(ExamFormDto form, CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return View(nameof(Form), new ExamFormViewModel
            {
                Options = await _examService.GetOptionsAsync(teacherId, cancellationToken),
                Form = form
            });
        }

        var result = await _examService.SaveExamAsync(teacherId, form, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"\"{result.Value!.Title}\" has been scheduled."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
/// <summary>The mark-entry grid for one of the teacher's sections.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Marks(Guid offeringId, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Enter marks";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction("Index", "Home");
        }

        var grid = await _resultService.GetEntryGridAsync(teacherId, offeringId, cancellationToken);

        if (grid is null)
        {
            TempData["ErrorMessage"] = "That course section was not found, or is not yours.";
            return RedirectToAction(nameof(Index));
        }

        return View(grid);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> SaveMarks(
        Guid offeringId,
        ResultEntryFormDto form,
        CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        // The offering always comes from the route, never the form body, so a crafted post
        // cannot redirect the save to a different section.
        form.OfferingId = offeringId;

        var result = await _resultService.SaveMarksAsync(teacherId, form, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"Marks saved for {form.Entries.Count} student(s). A registrar must publish them "
              + "before the students can see them."
            : result.Error!.Message;

        return RedirectToAction(nameof(Marks), new { offeringId });
    }

    /// <summary>
    /// Publishes every pending result for a section. Registrar-only: a teacher who can mark
    /// and publish would make the registrar role redundant.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.PublishResults)]
    public async Task<IActionResult> Publish(Guid offeringId, CancellationToken cancellationToken)
    {
        var result = await _resultService.PublishAsync(
            offeringId, _currentUser.UserId ?? Guid.Empty, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"{result.Value} result(s) published and released to students."
            : result.Error!.Message;

        return RedirectToAction(nameof(Marks), new { offeringId });
    }
}