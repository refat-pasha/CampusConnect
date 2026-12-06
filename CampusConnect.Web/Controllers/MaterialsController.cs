namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Materials;
using CampusConnect.Application.Services.Teaching;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Materials;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Study materials: browse and download for students, upload and withdraw for teachers.
/// </summary>
/// <remarks>
/// Downloads go through this controller and nothing else. The files live outside
/// <c>wwwroot</c> under randomised names, so there is no URL that maps to a disk path — the
/// only way to retrieve a file is an authorised request for its material id.
/// </remarks>
[Authorize]
public class MaterialsController : AppControllerBase
{
    private const long MaxUploadBytes = 20L * 1024 * 1024;

    private readonly IMaterialService _materials;
    private readonly ILogger<MaterialsController> _logger;

    public MaterialsController(
        IMaterialService materials,
        ILogger<MaterialsController> logger)
    {
        _materials = materials;
        _logger = logger;
    }

    /// <summary>Browse and search the materials visible to the signed-in user.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(
        Guid? offeringId,
        string? search,
        MaterialType? type,
        CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Study materials";

        return View(await _materials.GetBrowsePageAsync(offeringId, search, type, cancellationToken));
    }

    /// <summary>
    /// Streams a material to the browser after checking the caller's access.
    /// </summary>
    /// <remarks>
    /// The id identifies the material; the stored file name is looked up server-side and never
    /// appears in the URL. That is what makes the on-disk path unreachable directly.
    /// </remarks>
    [HttpGet]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var result = await _materials.GetForDownloadAsync(id, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        var download = result.Value!;

        // The response is a download, never an inline render: a stored PDF opened in the app's
        // origin could otherwise reach the rest of the session as same-origin content.
        return File(download.Content, download.ContentType, download.FileName);
    }

    /// <summary>Teacher upload form.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Upload(Guid? offeringId, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Upload material";

        var page = await _materials.GetBrowsePageAsync(offeringId, null, null, cancellationToken);
        var selected = offeringId ?? page.SelectedOfferingId ?? Guid.Empty;

        return View(new MaterialUploadViewModel
        {
            Offerings = page.Offerings,
            SelectedOfferingId = selected,
            Form = new MaterialUploadFormDto { OfferingId = selected }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Upload(
        MaterialUploadFormDto form,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return await Upload(form.OfferingId, cancellationToken);
        }

        if (file is null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Choose a file to upload.";
            return await Upload(form.OfferingId, cancellationToken);
        }

        await using var stream = file.OpenReadStream();

        var result = await _materials.UploadAsync(
            form,
            new MaterialUploadFile(stream, file.FileName, file.ContentType ?? string.Empty, file.Length),
            cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"'{form.Title}' has been published."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index), new { offeringId = form.OfferingId });
    }

    /// <summary>Withdraws a material. Teachers only, and only their own sections.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Withdraw(Guid id, Guid offeringId, CancellationToken cancellationToken)
    {
        var result = await _materials.ArchiveAsync(id, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? "The material has been withdrawn."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index), new { offeringId });
    }
}