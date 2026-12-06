using CampusConnect.Application.Services.Academics;
using CampusConnect.Application.Services.People;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.People;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Teaching staff. A teacher record carries the department that scopes their sections and
/// the weekly load ceiling the schedule builder checks against.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class TeachersController : AppControllerBase
{
    private readonly ITeacherService _service;
    private readonly ILookupService _lookups;

    public TeachersController(ITeacherService service, ILookupService lookups)
    {
        _service = service;
        _lookups = lookups;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Teachers";

        var query = BuildQuery();
        var page = await _service.GetPagedAsync(query, cancellationToken);

        return View(new TeacherListViewModel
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
        ViewData["Title"] = "New teacher";

        return View("Form", new TeacherFormViewModel
        {
            Departments = await AcademicControllerHelpers.ToOptions(
                _lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit teacher";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        var (firstName, lastName) = SplitName(dto.FullName);

        return View("Form", new TeacherFormViewModel
        {
            Id = dto.Id,
            EmployeeNumber = dto.EmployeeNumber,
            FirstName = firstName,
            LastName = lastName,
            Email = dto.Email,
            Phone = dto.Phone,
            Designation = dto.Designation,
            Qualification = dto.Qualification,
            Specialization = dto.Specialization,
            MaxWeeklyLoadHours = dto.MaxWeeklyLoadHours,
            DepartmentId = dto.DepartmentId,
            IsActive = dto.IsActive,
            Departments = await AcademicControllerHelpers.ToOptions(
                _lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(TeacherFormViewModel model, CancellationToken cancellationToken)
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

        TempData["StatusMessage"] = $"Teacher '{result.Value!.EmployeeNumber}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Teacher deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> RedisplayFormAsync(
        TeacherFormViewModel model,
        CancellationToken cancellationToken)
    {
        model.Departments = await AcademicControllerHelpers.ToOptions(
            _lookups.GetDepartmentsAsync(cancellationToken));

        ViewData["Title"] = model.Id is null ? "New teacher" : "Edit teacher";

        return View("Form", model);
    }

    private static (string First, string Last) SplitName(string fullName)
    {
        var trimmed = fullName.Trim();
        var index = trimmed.IndexOf(' ');

        return index <= 0
            ? (trimmed, string.Empty)
            : (trimmed[..index], trimmed[(index + 1)..].Trim());
    }
}
