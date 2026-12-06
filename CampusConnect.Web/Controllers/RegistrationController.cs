using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Enrollment;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Student-facing course registration.
/// </summary>
/// <remarks>
/// The acting student is resolved from <see cref="ICurrentUser.StudentId"/>, never from a
/// form field. A student therefore cannot register another student by editing a hidden id.
/// </remarks>
[Authorize(Policy = AppPolicies.StudentOnly)]
public class RegistrationController : AppControllerBase
{
    private readonly IRegistrationService _service;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RegistrationController> _logger;

    public RegistrationController(
        IRegistrationService service,
        ICurrentUser currentUser,
        ILogger<RegistrationController> logger)
    {
        _service = service;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>
    /// Resolves the acting student from claims. Returns false rather than throwing when the
    /// claim is absent, which happens if an account was created before it was linked to a
    /// Student record and the user has not signed in again since.
    /// </summary>
    private bool TryGetStudentId(out Guid studentId)
    {
        if (_currentUser.StudentId is { } id)
        {
            studentId = id;
            return true;
        }

        _logger.LogWarning(
            "No student_id claim for {User}. The account is not linked to a student record.",
            _currentUser.Email);

        studentId = Guid.Empty;
        return false;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Course registration";

        if (!TryGetStudentId(out var studentId))
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet. Please sign in again or contact the registrar.";
            return View(null);
        }

        var result = await _service.GetRegistrationPageAsync(studentId, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return View(null);
        }

        return View(result.Value);
    }

    /// <summary>Registers the current student for one offering.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(Guid offeringId, CancellationToken cancellationToken)
    {
        if (!TryGetStudentId(out var studentId))
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _service.RegisterAsync(studentId, offeringId, cancellationToken);

        if (result.IsSuccess)
        {
            TempData["StatusMessage"] =
                $"You are now registered for {result.Value!.CourseCode} — {result.Value.Title}.";
        }
        else
        {
            // Surface every violated rule, not just the first one.
            TempData["ErrorMessage"] = result.Error!.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(Guid registrationId, CancellationToken cancellationToken)
    {
        if (!TryGetStudentId(out var studentId))
        {
            TempData["ErrorMessage"] = "This login is not linked to a student record yet.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _service.DropAsync(studentId, registrationId, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "The course has been dropped." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}