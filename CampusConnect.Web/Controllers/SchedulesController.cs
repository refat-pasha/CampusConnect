namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.DTOs.Scheduling;
using CampusConnect.Application.Services.Academics;
using CampusConnect.Application.Services.Scheduling;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Scheduling;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Scheduling administration: the weekly timetable plus creating, moving and removing
/// class slots.
/// </summary>
/// <remarks>
/// Guarded by <see cref="AppPolicies.ManageSchedule"/>, so registrar and departmental staff
/// can book rooms while teachers and students only ever view their own timetables.
/// </remarks>
[Authorize(Policy = AppPolicies.ManageSchedule)]
public class SchedulesController : AppControllerBase
{
    private readonly IScheduleService _scheduleService;
    private readonly IClassroomService _classroomService;
    private readonly ILogger<SchedulesController> _logger;

    public SchedulesController(
        IScheduleService scheduleService,
        IClassroomService classroomService,
        ILogger<SchedulesController> logger)
    {
        _scheduleService = scheduleService;
        _classroomService = classroomService;
        _logger = logger;
    }

    /// <summary>The institution-wide weekly timetable.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Timetable";

        return View(await _scheduleService.GetTimetableAsync(null, cancellationToken));
    }

    /// <summary>Create form, or the edit form when <paramref name="id"/> is supplied.</summary>
    [HttpGet]
    public async Task<IActionResult> Form(Guid? id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = id is null ? "Add class slot" : "Edit class slot";

        var model = await BuildFormModelAsync(cancellationToken, scheduleId: id);

        if (id is not { } scheduleId)
        {
            return View(model);
        }

        var existing = (await _scheduleService.GetTimetableAsync(null, cancellationToken))
            .Days.SelectMany(d => d.Sessions)
            .FirstOrDefault(s => s.Id == scheduleId);

        if (existing is null)
        {
            TempData["ErrorMessage"] = "That class slot was not found.";
            return RedirectToAction(nameof(Index));
        }

        // Editing re-reads the stored slot so the form opens pre-filled.
        model.Form = new ScheduleFormDto
        {
            OfferingId = existing.OfferingId,
            ClassroomId = model.Classrooms.FirstOrDefault(c =>
                    string.Equals(c.Code, existing.ClassroomCode, StringComparison.OrdinalIgnoreCase))?.Id
                ?? Guid.Empty,
            DayOfWeek = existing.DayOfWeek,
            StartTime = existing.StartTime,
            EndTime = existing.EndTime,
            IsActive = true
        };

        return View(model);
    }

    /// <summary>
    /// Runs conflict detection without saving, so the administrator sees every problem
    /// before anything is written to the database.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Check(ScheduleFormDto form, Guid? id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return View(nameof(Form), await BuildFormModelAsync(cancellationToken, form, id));
        }

        var check = await _scheduleService.CheckConflictsAsync(form, id, cancellationToken);

        TempData[check.IsValid ? "StatusMessage" : "ErrorMessage"] = check.IsValid
            ? "No conflicts found. This slot can be saved."
            : string.Join(" ", check.Conflicts.Select(c => c.Message));

        return View(nameof(Form), await BuildFormModelAsync(cancellationToken, form, id));
    }

    /// <summary>
    /// Creates or updates a slot. Conflicts are re-evaluated here rather than trusted from the
    /// form, because another administrator may have booked the room in the meantime.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ScheduleFormDto form, Guid? id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return View(nameof(Form), await BuildFormModelAsync(cancellationToken, form, id));
        }

        var result = await _scheduleService.SaveAsync(form, id, cancellationToken);

        if (result.IsSuccess)
        {
            var saved = result.Value!;

            TempData["StatusMessage"] =
                $"{saved.CourseCode} {saved.SectionCode} scheduled for {saved.DayOfWeek} " +
                $"{saved.TimeRange} in {saved.ClassroomCode}.";

            _logger.LogInformation(
                "Schedule {Action}: offering {OfferingId} on {Day} {Start}-{End} in room {ClassroomId}.",
                id is null ? "created" : "updated",
                form.OfferingId, form.DayOfWeek, form.StartTime, form.EndTime, form.ClassroomId);
        }
        else
        {
            TempData["ErrorMessage"] = result.Error!.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _scheduleService.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "The class slot has been removed." : result.Error!.Message;

        if (result.IsSuccess)
        {
            _logger.LogInformation("Schedule deleted: {ScheduleId}.", id);
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Loads the pickers the form needs. Shared by every path that re-renders the form, so a
    /// validation failure or a conflict report comes back with a fully populated page.
    /// </summary>
    private async Task<ScheduleFormViewModel> BuildFormModelAsync(
        CancellationToken cancellationToken,
        ScheduleFormDto? form = null,
        Guid? scheduleId = null)
        => new()
        {
            Form = form ?? new ScheduleFormDto(),
            ScheduleId = scheduleId,
            Offerings = await _scheduleService.GetOfferingsAsync(cancellationToken),
            Classrooms = await _classroomService.GetAllAsync(cancellationToken)
        };
}