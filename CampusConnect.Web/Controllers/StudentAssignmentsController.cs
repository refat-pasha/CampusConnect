namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Rules;
using CampusConnect.Application.Services.Teaching;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Student-side assignments: list what is due, upload work, and read the marks back.
/// </summary>
/// <remarks>
/// The acting student comes from <see cref="ICurrentUser.StudentId"/>, never from the route,
/// and the service re-checks enrolment on every write. Files are streamed through an
/// authorized action rather than served from a guessable URL.
/// </remarks>
[Authorize(Policy = AppPolicies.StudentOnly)]
public class StudentAssignmentsController : AppControllerBase
{
    private readonly IAssignmentService _service;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<StudentAssignmentsController> _logger;

    public StudentAssignmentsController(
        IAssignmentService service,
        ICurrentUser currentUser,
        ILogger<StudentAssignmentsController> logger)
    {
        _service = service;
        _currentUser = currentUser;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Assignments";

        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet. Please sign in again or contact the registrar.";

            return View(new Application.DTOs.Assignments.StudentAssignmentListDto());
        }

        return View(await _service.GetStudentAssignmentsAsync(studentId, cancellationToken));
    }

    /// <summary>Uploads or replaces the signed-in student's submission file.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> Submit(
        Guid assignmentId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a student record yet.";
            return RedirectToAction(nameof(Index));
        }

        if (file is null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Choose a file before submitting.";
            return RedirectToAction(nameof(Index));
        }

        Result<Guid> result;

        try
        {
            await using var stream = file.OpenReadStream();
            result = await _service.SubmitAsync(
                studentId, assignmentId, stream, file.FileName, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            // A disallowed extension or an oversized file. Reported as a form error, because
            // the student needs to pick a different file rather than retry the same one.
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? "Your submission has been recorded."
            : result.Error!.Message;

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Streams the signed-in student's own submission file.</summary>
    [HttpGet]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.StudentId is not { } studentId)
        {
            return Forbid();
        }

        var result = await _service.GetSubmissionFileForStudentAsync(studentId, id, cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        var file = result.Value!;
        var stream = await _service.OpenFileAsync(file.StoredFileName, cancellationToken);

        if (stream is null)
        {
            TempData["ErrorMessage"] = "That file could not be opened.";
            return RedirectToAction(nameof(Index));
        }

        // The stored name is never exposed as a URL; only the original name is used in the
        // header, so a client cannot infer the on-disk path.
        //
        // Content type is derived from the stored extension, never from the uploaded row's
        // ContentType column: that column holds the uploader's declared type, so echoing it lets
        // a student declare text/html and have this response render script in the app's origin.
        return File(
            stream,
            StoredFileContentType.AlwaysDownload,
            SanitiseDownloadName(file.OriginalFileName));
    }

    /// <summary>
    /// Strips a client-supplied file name down to something safe for the
    /// <c>Content-Disposition</c> header.
    /// <para>
    /// The name is attacker-controlled. Path separators and control characters are removed so the
    /// header cannot be broken out of, and the result is reduced to its final segment so a name
    /// like <c>..\..\evil.pdf</c> cannot imply a path to the reader.
    /// </para>
    /// </summary>
    private static string SanitiseDownloadName(string? originalFileName)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            return "attachment";
        }

        var name = Path.GetFileName(originalFileName);

        // Anything that could terminate the header token or inject a new one.
        var cleaned = new string(name
            .Where(c => !char.IsControl(c) && c != '"' && c != '\\' && c != ';')
            .ToArray())
            .Trim();

        return cleaned.Length > 0 ? cleaned[..Math.Min(cleaned.Length, 120)] : "attachment";
    }

    /// <summary>Streams an assignment attachment for a section the student is enrolled in.</summary>
    [HttpGet]
    public async Task<IActionResult> Attachment(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.StudentId is not { } studentId)
        {
            return Forbid();
        }

        var result = await _service.GetAttachmentForStudentAsync(studentId, id, cancellationToken);

        if (result.IsFailure || result.Value!.StoredFileName is null)
        {
            TempData["ErrorMessage"] = result.IsFailure
                ? result.Error!.Message
                : "This assignment has no attachment.";

            return RedirectToAction(nameof(Index));
        }

        var file = result.Value!;
        var stream = await _service.OpenFileAsync(file.StoredFileName, cancellationToken);

        if (stream is null)
        {
            TempData["ErrorMessage"] = "That file could not be opened.";
            return RedirectToAction(nameof(Index));
        }

        // Sanitised like the other download path. ASP.NET Core already quotes and escapes the
        // Content-Disposition value, so this is not currently exploitable — but the two paths
        // disagreed, and the helper exists precisely because the raw value was considered
        // unsafe. One rule for both.
        return File(stream, "application/octet-stream", SanitiseDownloadName(file.OriginalFileName));
    }
}