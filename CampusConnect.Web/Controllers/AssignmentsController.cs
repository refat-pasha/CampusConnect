namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Assignments;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Teaching;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Assignments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Teacher-side assignment management: set work, and grade what comes back.
/// </summary>
/// <remarks>
/// The acting teacher comes from <see cref="ICurrentUser.TeacherId"/>, and the service
/// additionally verifies ownership of the offering or assignment, so a crafted post cannot
/// set or grade work on another teacher's section.
/// </remarks>
[Authorize(Policy = AppPolicies.TeacherOnly)]
public class AssignmentsController : AppControllerBase
{
    private readonly IAssignmentService _service;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AssignmentsController> _logger;

    public AssignmentsController(
        IAssignmentService service,
        ICurrentUser currentUser,
        ILogger<AssignmentsController> logger)
    {
        _service = service;
        _currentUser = currentUser;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Assignments";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected();
        }

        return View(new AssignmentIndexViewModel
        {
            Assignments = await _service.GetTeacherAssignmentsAsync(teacherId, cancellationToken),
            Now = DateTime.Now
        });
    }

    [HttpGet]
    public async Task<IActionResult> Form(Guid? id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = id is null ? "New assignment" : "Edit assignment";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected();
        }

        var model = new AssignmentFormViewModel
        {
            Offerings = await _service.GetTeacherOfferingsAsync(teacherId, cancellationToken)
        };

        if (id is not { } assignmentId)
        {
            model.Form.DueAt = DateTime.Now.AddDays(7);
            return View(model);
        }

        var existing = (await _service.GetTeacherAssignmentsAsync(teacherId, cancellationToken))
            .FirstOrDefault(a => a.Id == assignmentId);

        if (existing is null)
        {
            TempData["ErrorMessage"] = "That assignment was not found.";
            return RedirectToAction(nameof(Index));
        }

        model.Form = new AssignmentFormDto
        {
            Id = existing.Id,
            OfferingId = existing.OfferingId,
            Title = existing.Title,
            Description = existing.Description,
            DueAt = existing.DueAt,
            MaxMarks = existing.MaxMarks,
            AllowsLateSubmission = existing.AllowsLateSubmission,
            IsGraded = existing.IsGraded,
            IsPublished = existing.IsPublished
        };

        return View(model);
    }
[HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(
        AssignmentFormDto form,
        IFormFile? attachment,
        CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return View(nameof(Form), await RebuildFormAsync(teacherId, form, cancellationToken));
        }

        StoredFile? stored = null;

        if (attachment is { Length: > 0 })
        {
            try
            {
                await using var stream = attachment.OpenReadStream();
                stored = await _service.StoreAttachmentAsync(
                    stream, attachment.FileName, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
            {
                // Storage rejects a disallowed extension or an oversized file. Surfaced as a
                // form error rather than a 500, because it is the teacher's mistake to fix.
                TempData["ErrorMessage"] = ex.Message;
                return View(nameof(Form), await RebuildFormAsync(teacherId, form, cancellationToken));
            }
        }

        var result = await _service.SaveAssignmentAsync(teacherId, form, stored, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"\"{result.Value!.Title}\" has been saved."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            return RedirectToAction(nameof(Index));
        }

        var result = await _service.DeleteAssignmentAsync(teacherId, id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "The assignment has been removed." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Grade(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Grade submissions";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected();
        }

        var result = await _service.GetGradingAsync(teacherId, id, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        return View(result.Value!);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordGrade(
        Guid assignmentId,
        Guid submissionId,
        decimal marksAwarded,
        string? feedback,
        CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _service.GradeAsync(
            teacherId, submissionId, marksAwarded, feedback, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Marks recorded." : result.Error!.Message;

        return RedirectToAction(nameof(Grade), new { id = assignmentId });
    }

    /// <summary>Reloads the pickers so a rejected form comes back complete, not blank.</summary>
    private async Task<AssignmentFormViewModel> RebuildFormAsync(
        Guid teacherId,
        AssignmentFormDto form,
        CancellationToken cancellationToken)
        => new()
        {
            Form = form,
            Offerings = await _service.GetTeacherOfferingsAsync(teacherId, cancellationToken)
        };

    private IActionResult Disconnected()
    {
        TempData["ErrorMessage"] =
            "This login is not linked to a teacher record yet. Please sign in again or contact the registrar.";

        return View(new AssignmentIndexViewModel { Now = DateTime.Now });
    }
}