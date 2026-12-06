namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Fees;
using CampusConnect.Application.Services.Reporting;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Fees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Fee viewing for students, and collection, reversal and bursary awarding for finance.
/// </summary>
/// <remarks>
/// The split is the point of the phase. A student may read their own sheet and nothing else;
/// taking money and waiving fees is <see cref="AppPolicies.ManageFees"/>, which the registrar and
/// finance officer hold but teachers do not. A teacher who could waive a fee could effectively
/// set its own price.
/// </remarks>
public class FeesController : AppControllerBase
{
    private readonly IFeeService _feeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<FeesController> _logger;

    public FeesController(
        IFeeService feeService,
        ICurrentUser currentUser,
        ILogger<FeesController> logger)
    {
        _feeService = feeService;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>A student's own fee sheets, with the itemised breakdown.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public async Task<IActionResult> MyFees(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "My fees";

        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a student record yet.";
            return RedirectToAction("Index", "Home");
        }

        var page = await _feeService.GetStudentFeePageAsync(studentId, cancellationToken);

        if (page is null)
        {
            TempData["StatusMessage"] = "You have not been issued any fee sheets yet.";
            return View(new StudentFeePageDto { StudentId = studentId });
        }

        return View(page);
    }

    /// <summary>
    /// Downloads the student's own fee statement as a PDF.
    /// <para>
    /// Like the fee screen itself, the student id comes from the principal so this cannot be
    /// pointed at another student's statement.
    /// </para>
    /// </summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public async Task<IActionResult> StatementPdf(
        [FromServices] IReportService reports,
        CancellationToken cancellationToken)
    {
        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] = "This login is not linked to a student record yet.";
            return RedirectToAction("Index", "Home");
        }

        var file = await reports.FeeStatementAsync(studentId, cancellationToken);

        if (file is null)
        {
            TempData["StatusMessage"] = "You have not been issued any fee sheets yet.";
            return RedirectToAction(nameof(MyFees));
        }

        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>The finance ledger: every sheet, its balance and whether it is overdue.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.ManageFees)]
    public async Task<IActionResult> Ledger(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Fees";

        var (rows, summary) = await _feeService.GetLedgerAsync(cancellationToken);

        return View(new FeeLedgerViewModel
        {
            Rows = rows,
            Summary = summary
        });
    }

    /// <summary>Records a payment against a fee sheet.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.ManageFees)]
    public async Task<IActionResult> RecordPayment(PaymentFormDto form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please correct the highlighted fields.";
            return RedirectToAction(nameof(Ledger));
        }

        var result = await _feeService.RecordPaymentAsync(
            _currentUser.UserId ?? Guid.Empty, form, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"Payment recorded. Receipt {result.Value}."
            : result.Error!.Message;

        return RedirectToAction(nameof(Ledger));
    }

    /// <summary>
    /// Reverses a payment. The row is kept and flagged rather than deleted: a finance record
    /// that can vanish cannot be audited.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.ManageFees)]
    public async Task<IActionResult> ReversePayment(Guid paymentId, CancellationToken cancellationToken)
    {
        var result = await _feeService.ReversePaymentAsync(paymentId, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? "Payment reversed and the student's balance restored."
            : result.Error!.Message;

        return RedirectToAction(nameof(Ledger));
    }

    /// <summary>Awards a scholarship, discounting a student's outstanding sheet.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.ManageFees)]
    public async Task<IActionResult> Award(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Award scholarship";

        var (students, scholarships) = await _feeService.GetAwardOptionsAsync(cancellationToken);

        return View(new ScholarshipAwardViewModel
        {
            Students = students,
            Scholarships = scholarships,
            Form = new ScholarshipAwardFormDto()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppPolicies.ManageFees)]
    public async Task<IActionResult> Award(
        ScholarshipAwardFormDto form,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please choose a student and a scholarship.";
            return RedirectToAction(nameof(Award));
        }

        var result = await _feeService.AwardScholarshipAsync(form, cancellationToken);

        TempData[result.IsSuccess ? "StatusMessage" : "ErrorMessage"] = result.IsSuccess
            ? $"Scholarship awarded. {result.Value:N2} discounted from the student's balance."
            : result.Error!.Message;

        return RedirectToAction(nameof(Ledger));
    }
}