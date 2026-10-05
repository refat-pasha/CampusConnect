using CampusConnect.Application.Services.Academics;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Department master data. Readable by staff; changes are restricted to administrators
/// because a department is the root of the academic hierarchy.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class DepartmentsController : AppControllerBase
{
    private readonly IDepartmentService _service;

    public DepartmentsController(IDepartmentService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Departments";

        var page = await _service.GetPagedAsync(BuildQuery(), cancellationToken);

        return View(new DepartmentListViewModel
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
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "New department";
        return View("Form", new DepartmentFormViewModel { IsActive = true });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit department";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new DepartmentFormViewModel
        {
            Id = dto.Id,
            Code = dto.Code,
            Name = dto.Name,
            Description = dto.Description,
            FacultyName = dto.FacultyName,
            IsActive = dto.IsActive
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DepartmentFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = model.Id == null ? "New department" : "Edit department";
            return View("Form", model);
        }

        var form = model.ToFormDto();

        var result = model.Id is { } id
            ? await _service.UpdateAsync(id, form, cancellationToken)
            : await _service.CreateAsync(form, cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            ViewData["Title"] = model.Id == null ? "New department" : "Edit department";
            return View("Form", model);
        }

        TempData["StatusMessage"] = $"Department '{result.Value!.Name}' has been saved.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Soft delete. Requires an explicit confirmation from the user, which the view
    /// enforces through a confirm dialog before posting.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Department deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}