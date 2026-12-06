namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Attendance;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Teaching;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Attendance screens for teachers. Students see their own record through
/// <see cref="TimetableController"/>'s sibling view rather than this one.
/// </summary>
/// <remarks>
/// The acting teacher is resolved from <see cref="ICurrentUser.TeacherId"/>, never from a
/// form field, and the service additionally verifies the teacher owns the offering. A crafted
/// post therefore cannot mark attendance for somebody else's section.
/// </remarks>
[Authorize(Policy = AppPolicies.TeacherOnly)]
public class AttendanceController : AppControllerBase
{
    private readonly IAttendanceService _service;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AttendanceController> _logger;

    public AttendanceController(
        IAttendanceService service,
        ICurrentUser currentUser,
        ILogger<AttendanceController> logger)
    {
        _service = service;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>A teacher's sections, each linking to a chosen date's sheet.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Attendance";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected();
        }

        var model = new AttendanceIndexViewModel
        {
            SelectedDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Sections = await BuildSectionsAsync(
                teacherId, date ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken)
        };

        return View(model);
    }

    /// <summary>The markable sheet for one section on one date.</summary>
    [HttpGet]
    public async Task<IActionResult> Take(
        Guid offeringId,
        DateOnly? date,
        CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Take attendance";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected();
        }

        var sessionDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await _service.GetSheetAsync(teacherId, offeringId, sessionDate, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        var sheet = result.Value!;

        return View(new AttendanceSheetViewModel
        {
            Sheet = sheet,
            Form = new AttendanceSheetFormDto
            {
                SessionId = sheet.SessionId,
                OfferingId = sheet.OfferingId,
                SessionDate = sheet.SessionDate,
                IsFinalized = sheet.IsFinalized
            },
            // Ownership was already established by GetSheetAsync above, so the history call
            // repeats the same check and can only pass.
            History = (await _service.GetSessionHistoryAsync(teacherId, offeringId, cancellationToken)).Value ?? []
        });
    }
/// <summary>Records the sheet. Every violation is reported, not just the first.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(
        Guid offeringId,
        AttendanceSheetFormDto form,
        CancellationToken cancellationToken)
    {
        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        // The offering always comes from the route, never from the form body, so a crafted
        // post cannot redirect the save to a different section.
        form.OfferingId = offeringId;

        var result = await _service.SaveSheetAsync(teacherId, form, cancellationToken);

        if (result.IsSuccess)
        {
            TempData["StatusMessage"] =
                $"Attendance saved for {form.SessionDate:dd MMM yyyy} — " +
                $"{form.Entries.Count} student(s) recorded.";

            _logger.LogInformation(
                "Attendance recorded by teacher {TeacherId} for offering {OfferingId} on {Date} ({Count} records).",
                teacherId, offeringId, form.SessionDate, form.Entries.Count);
        }
        else
        {
            TempData["ErrorMessage"] = result.Error!.Message;
        }

        // Re-open the same date using the invariant format the binder expects. Round-tripping the
        // DateOnly through ToString() would emit a culture-specific value that fails to parse
        // back into the same date.
        return RedirectToAction(
            nameof(Take),
            new { offeringId, date = form.SessionDate.ToString("yyyy-MM-dd") });
    }

    /// <summary>Per-student attendance for a whole section, for its own teacher only.</summary>
    [HttpGet]
    public async Task<IActionResult> Report(Guid offeringId, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Attendance report";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a teacher record yet.";
            return RedirectToAction(nameof(Index));
        }

        // Owner-scoped in the service. This action used to forward the route's offeringId
        // straight to the repository, so any teacher could read any section's roster by
        // editing the query string.
        var result = await _service.GetCourseReportAsync(teacherId, offeringId, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        var report = result.Value!;

        if (string.IsNullOrWhiteSpace(report.CourseCode))
        {
            TempData["ErrorMessage"] = "That course offering was not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(report);
    }

    /// <summary>Sections the teacher owns, with the session count for each.</summary>
    private async Task<IReadOnlyList<AttendanceSectionViewModel>> BuildSectionsAsync(
        Guid teacherId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var sections = new List<AttendanceSectionViewModel>();

        foreach (var offering in await _service.GetTeacherOfferingsAsync(teacherId, cancellationToken))
        {
            sections.Add(new AttendanceSectionViewModel
            {
                OfferingId = offering.Id,
                CourseCode = offering.CourseCode,
                CourseTitle = offering.CourseTitle,
                SectionCode = offering.SectionCode,
                EnrolledCount = offering.EnrolledCount,
                SessionsHeld = await _service.CountSessionsAsync(offering.Id, cancellationToken),
                SheetDate = date
            });
        }

        return sections;
    }

    /// <summary>
    /// Renders an empty page when the login is not linked to a Teacher record, which happens
    /// for accounts created before the academic seed ran.
    /// </summary>
    private IActionResult Disconnected()
    {
        _logger.LogWarning(
            "No teacher record is linked to {Email}; attendance screens are unavailable.",
            _currentUser.Email);

        TempData["ErrorMessage"] =
            "This login is not linked to a teacher record yet. Please sign in again or contact the registrar.";

        return View(new AttendanceIndexViewModel
        {
            SelectedDate = DateOnly.FromDateTime(DateTime.UtcNow)
        });
    }
}