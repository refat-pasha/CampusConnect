using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Services.Academics;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Academics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Physical rooms. The schedule builder's conflict detector refuses to double-book a room,
/// so capacity and active state here directly constrain what can be timetabled.
/// </summary>
[Authorize(Policy = AppPolicies.ViewReports)]
public class ClassroomsController : AppControllerBase
{
    private readonly IClassroomService _service;

    public ClassroomsController(IClassroomService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Classrooms";

        var page = await _service.GetPagedAsync(BuildQuery(), cancellationToken);

        return View(new ClassroomListViewModel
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
        ViewData["Title"] = "New classroom";

        return View("Form", new ClassroomFormViewModel());
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Edit classroom";

        var dto = await _service.GetByIdAsync(id, cancellationToken);

        if (dto is null)
        {
            return NotFound();
        }

        return View("Form", new ClassroomFormViewModel
        {
            Id = dto.Id,
            Code = dto.Code,
            Building = dto.Building,
            RoomNumber = dto.RoomNumber,
            Capacity = dto.Capacity,
            RoomType = Enum.TryParse<Domain.Enums.RoomType>(dto.RoomType, out var roomType)
                ? roomType
                : Domain.Enums.RoomType.Lecture,
            HasProjector = dto.HasProjector,
            IsActive = dto.IsActive
        });
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ClassroomFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = model.Id is null ? "New classroom" : "Edit classroom";

            return View("Form", model);
        }

        var result = model.Id is { } id
            ? await _service.UpdateAsync(id, model.ToFormDto(), cancellationToken)
            : await _service.CreateAsync(model.ToFormDto(), cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            ViewData["Title"] = model.Id is null ? "New classroom" : "Edit classroom";

            return View("Form", model);
        }

        TempData["StatusMessage"] = $"Classroom '{result.Value!.Code}' has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.DeleteAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] =
            result.IsSuccess ? "Classroom deleted." : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }
}
