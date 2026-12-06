using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Services.Academics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Degree programs. A program sits under a department and drives curriculum, batch intake
/// and degree-progress calculations.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class ProgramsController : AppControllerBase
{
    private readonly IProgramService _service;
    private readonly ILookupService _lookups;

    public ProgramsController(IProgramService service, ILookupService lookups)
    {
        _service = service;
        _lookups = lookups;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Programs";

        var query = BuildQuery();
        var page = await _service.GetPagedAsync(query, cancellationToken);

        return View(new ProgramListViewModel
        {
            Items = page.Items,
            TotalCount = page.TotalCount,
            PageNumber = page.PageNumber,
            TotalPages = page.TotalPages,
            Search = Request.Query["search"].ToString(),
            ActiveOnly = query.ActiveOnly,
            DepartmentId = query.DepartmentId,
            Departments = await AcademicControllerHelpers.ToOptions(
                _lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "New program";

        return View("Form", new ProgramFormViewModel
        {
            Departments = await AcademicControllerHelpers.ToOptions(
                _lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit program";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new ProgramFormViewModel
        {
            Id = dto.Id,
            Code = dto.Code,
            Name = dto.Name,
            Description = dto.Description,
            Level = Enum.TryParse<Domain.Enums.ProgramLevel>(dto.Level, out var level)
                ? level
                : Domain.Enums.ProgramLevel.Undergraduate,
            DurationInSemesters = dto.DurationInSemesters,
            TotalCreditsRequired = dto.TotalCreditsRequired,
            DepartmentId = dto.DepartmentId,
            IsActive = dto.IsActive,
            Departments = await AcademicControllerHelpers.ToOptions(
                _lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ProgramFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayFormAsync(model, cancellationToken);
        }

        var result = model.Id is { } id
            ? await _service.UpdateAsync(id, model.ToFormDto(), cancellationToken)
            : await _service.CreateAsync(model.ToFormDto(), cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);

            return await RedisplayFormAsync(model, cancellationToken);
        }

        TempData["StatusMessage"] = $"Program '{result.Value!.Name}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Program deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> RedisplayFormAsync(
        ProgramFormViewModel model,
        CancellationToken cancellationToken)
    {
        model.Departments = await AcademicControllerHelpers.ToOptions(
            _lookups.GetDepartmentsAsync(cancellationToken));

        ViewData["Title"] = model.Id is null ? "New program" : "Edit program";

        return View("Form", model);
    }
}

/// <summary>Small conversion shared by the academic controllers.</summary>
internal static class AcademicControllerHelpers
{
    public static async Task<IReadOnlyList<SelectOption>> ToOptions(
        Task<IReadOnlyList<LookupOption>> source)
        => (await source).Select(o => new SelectOption(o.Value, o.Text, o.ParentId)).ToList();
}
