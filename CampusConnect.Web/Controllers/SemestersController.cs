using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Services.Academics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Academic calendar. Semesters carry the registration, drop and exam windows the rule
/// engine reads, so this is registrar/administrative work.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class SemestersController : AppControllerBase
{
    private readonly ISemesterService _service;

    public SemestersController(ISemesterService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Semesters";

        var page = await _service.GetPagedAsync(BuildQuery(), cancellationToken);

        return View(new SemesterListViewModel
        {
            Items = page.Items,
            TotalCount = page.TotalCount,
            PageNumber = page.PageNumber,
            TotalPages = page.TotalPages,
            Search = Request.Query["search"].ToString(),
            ActiveOnly = BuildQuery().ActiveOnly
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public IActionResult Create()
    {
        ViewData["Title"] = "New semester";

        return View("Form", new SemesterFormViewModel());
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit semester";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new SemesterFormViewModel
        {
            Id = dto.Id,
            Name = dto.Name,
            Code = dto.Code,
            AcademicYear = dto.AcademicYear,
            Term = Enum.TryParse<Domain.Enums.Term>(dto.Term, out var term)
                ? term
                : Domain.Enums.Term.Fall,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            RegistrationStart = dto.RegistrationStart,
            RegistrationEnd = dto.RegistrationEnd,
            DropStart = dto.DropStart,
            DropEnd = dto.DropEnd,
            ExamStart = dto.ExamStart,
            ExamEnd = dto.ExamEnd,
            IsRegistrationOpen = dto.IsRegistrationOpen,
            IsActive = dto.IsActive
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SemesterFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = model.Id is null ? "New semester" : "Edit semester";

            return View("Form", model);
        }

        var result = model.Id is { } id
            ? await _service.UpdateAsync(id, model.ToFormDto(), cancellationToken)
            : await _service.CreateAsync(model.ToFormDto(), cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            ViewData["Title"] = model.Id is null ? "New semester" : "Edit semester";

            return View("Form", model);
        }

        TempData["StatusMessage"] = $"Semester '{result.Value!.Name}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Marks the semester as current, clearing the flag elsewhere. Kept as a POST because it
    /// mutates state and a filtered unique index permits only one current semester.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCurrent(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.SetCurrentAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Current semester updated." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Semester deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}
