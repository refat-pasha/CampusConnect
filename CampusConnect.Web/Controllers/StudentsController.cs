using CampusConnect.Application.Services.Academics;
using CampusConnect.Application.Services.People;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using CampusConnect.Web.ViewModels.People;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Student records. Personal data, so reads are limited to the roles that already see
/// reports, and every write is administrative.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class StudentsController : AppControllerBase
{
    private readonly IStudentService _service;
    private readonly ILookupService _lookups;

    public StudentsController(IStudentService service, ILookupService lookups)
    {
        _service = service;
        _lookups = lookups;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Students";

        var query = BuildQuery();
        var page = await _service.GetPagedAsync(query, cancellationToken);

        return View(new StudentListViewModel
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
        ViewData["Title"] = "New student";

        return View("Form", new StudentFormViewModel
        {
            Lookups = await GetLookupsAsync(cancellationToken)
        });
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit student";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new StudentFormViewModel
        {
            Id = dto.Id,
            StudentNumber = dto.StudentNumber,
            // FullName is a computed column, so the edit form splits it back into its parts.
            FirstName = SplitName(dto.FullName).First,
            LastName = SplitName(dto.FullName).Last,
            Email = dto.Email,
            Phone = dto.Phone,
            Gender = Enum.TryParse<Domain.Enums.Gender>(dto.Gender, out var gender)
                ? gender
                : Domain.Enums.Gender.Unspecified,
            DepartmentId = dto.DepartmentId,
            ProgramId = dto.ProgramId,
            BatchId = dto.BatchId,
            AdmissionDate = dto.AdmissionDate,
            IsActive = dto.IsActive,
            Lookups = await GetLookupsAsync(cancellationToken)
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(StudentFormViewModel model, CancellationToken cancellationToken)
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

        TempData["StatusMessage"] = $"Student '{result.Value!.StudentNumber}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Student deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    private async Task<AcademicLookups> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var lookups = await _lookups.GetAcademicLookupsAsync(cancellationToken);

        return new AcademicLookups
        {
            Departments = lookups.Departments.Select(o => new SelectOption(o.Value, o.Text)).ToList(),
            Programs = lookups.Programs.Select(o => new SelectOption(o.Value, o.Text, o.ParentId)).ToList(),
            Batches = lookups.Batches.Select(o => new SelectOption(o.Value, o.Text, o.ParentId)).ToList()
        };
    }

    private async Task<IActionResult> RedisplayFormAsync(
        StudentFormViewModel model,
        CancellationToken cancellationToken)
    {
        model.Lookups = await GetLookupsAsync(cancellationToken);
        ViewData["Title"] = model.Id is null ? "New student" : "Edit student";

        return View("Form", model);
    }

    /// <summary>
    /// Splits a display name on the first space. A person with a single name keeps it as the
    /// first name rather than producing an empty last name, which the form requires.
    /// </summary>
    private static (string First, string Last) SplitName(string fullName)
    {
        var trimmed = fullName.Trim();
        var index = trimmed.IndexOf(' ');

        return index <= 0
            ? (trimmed, string.Empty)
            : (trimmed[..index], trimmed[(index + 1)..].Trim());
    }
}
