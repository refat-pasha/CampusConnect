using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Services.Academics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Course catalogue. Readable by anyone who can see reports; changes are administrative
/// because a course is referenced by prerequisites, offerings, results and fees.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class CoursesController : AppControllerBase
{
    private readonly ICourseService _service;
    private readonly ILookupService _lookups;

    public CoursesController(ICourseService service, ILookupService lookups)
    {
        _service = service;
        _lookups = lookups;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Courses";

        var query = BuildQuery();
        var page = await _service.GetPagedAsync(query, cancellationToken);

        return View(new CourseListViewModel
        {
            Items = page.Items,
            TotalCount = page.TotalCount,
            PageNumber = page.PageNumber,
            TotalPages = page.TotalPages,
            Search = Request.Query["search"].ToString(),
            ActiveOnly = query.ActiveOnly,
            DepartmentId = query.DepartmentId,
            Departments = await AcademicControllerHelpers.ToOptions(_lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "New course";

        return View("Form", new CourseFormViewModel
        {
            Departments = await AcademicControllerHelpers.ToOptions(_lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit course";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new CourseFormViewModel
        {
            Id = dto.Id,
            Code = dto.Code,
            Title = dto.Title,
            Description = dto.Description,
            CreditHours = dto.CreditHours,
            ContactHours = dto.ContactHours,
            Level = dto.Level,
            CourseType = Enum.TryParse<Domain.Enums.CourseType>(dto.CourseType, out var type)
                ? type
                : Domain.Enums.CourseType.Core,
            DepartmentId = dto.DepartmentId,
            IsLab = dto.IsLab,
            IsActive = dto.IsActive,
            Departments = await AcademicControllerHelpers.ToOptions(_lookups.GetDepartmentsAsync(cancellationToken))
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CourseFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.Departments = await AcademicControllerHelpers.ToOptions(_lookups.GetDepartmentsAsync(cancellationToken));
            ViewData["Title"] = model.Id is null ? "New course" : "Edit course";

            return View("Form", model);
        }

        var result = model.Id is { } id
            ? await _service.UpdateAsync(id, model.ToFormDto(), cancellationToken)
            : await _service.CreateAsync(model.ToFormDto(), cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            model.Departments = await AcademicControllerHelpers.ToOptions(_lookups.GetDepartmentsAsync(cancellationToken));
            ViewData["Title"] = model.Id is null ? "New course" : "Edit course";

            return View("Form", model);
        }

        TempData["StatusMessage"] = $"Course '{result.Value!.Code}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Course deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}
