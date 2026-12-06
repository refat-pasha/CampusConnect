namespace CampusConnect.Web.Controllers;

using CampusConnect.Application.DTOs.Attendance;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Options;
using CampusConnect.Application.Services.Scheduling;
using CampusConnect.Application.Services.Teaching;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.ViewModels.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

/// <summary>
/// Personal timetables for teachers and students.
/// </summary>
/// <remarks>
/// Ownership is resolved from <see cref="ICurrentUser"/>, never from a route or form value,
/// so a signed-in teacher cannot read another teacher's timetable by editing the URL.
/// </remarks>
[Authorize]
public class TimetableController : AppControllerBase
{
    private readonly IScheduleService _scheduleService;
    private readonly IAttendanceService _attendanceService;
    private readonly ICurrentUser _currentUser;
    private readonly AttendancePolicyOptions _policy;
    private readonly ILogger<TimetableController> _logger;

    public TimetableController(
        IScheduleService scheduleService,
        IAttendanceService attendanceService,
        ICurrentUser currentUser,
        IOptions<AttendancePolicyOptions> policy,
        ILogger<TimetableController> logger)
    {
        _scheduleService = scheduleService;
        _attendanceService = attendanceService;
        _currentUser = currentUser;
        _policy = policy.Value;
        _logger = logger;
    }

    /// <summary>Routes the signed-in user to the timetable that matches their role.</summary>
    [HttpGet]
    public IActionResult Index()
        => User.IsInRole(AppRoles.Teacher) || _currentUser.TeacherId is not null
            ? RedirectToAction(nameof(Teacher))
            : _currentUser.StudentId is not null
                ? RedirectToAction(nameof(Student))
                : RedirectToAction("Index", "Home");

    [HttpGet]
    [Authorize(Policy = AppPolicies.TeacherOnly)]
    public async Task<IActionResult> Teacher(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "My teaching timetable";

        if (_currentUser.TeacherId is not { } teacherId)
        {
            return Disconnected("teacher");
        }

        return View(await _scheduleService.GetTeacherTimetableAsync(teacherId, cancellationToken));
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public async Task<IActionResult> Student(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "My timetable";

        if (_currentUser.StudentId is not { } studentId)
        {
            return Disconnected("student");
        }

        return View(await _scheduleService.GetStudentTimetableAsync(studentId, cancellationToken));
    }

    /// <summary>
    /// Renders an empty timetable with an explanation when the login is not yet linked to an
    /// academic record, which happens for accounts created before seeding.
    /// </summary>
    private IActionResult Disconnected(string role)
    {
        _logger.LogWarning(
            "No {Role} record is linked to {Email}; showing an empty timetable.",
            role, _currentUser.Email);

        TempData["ErrorMessage"] =
            $"This login is not linked to a {role} record yet. " +
            "Please sign in again or contact the registrar.";

        return View(new Application.DTOs.Scheduling.TimetableDto { Title = $"My {role} timetable" });
    }

    /// <summary>
    /// The signed-in student's own attendance record. Ownership comes from claims, so a
    /// student cannot read another student's attendance by editing the URL.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public async Task<IActionResult> Attendance(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "My attendance";

        if (_currentUser.StudentId is not { } studentId)
        {
            TempData["ErrorMessage"] =
                "This login is not linked to a student record yet. " +
                "Please sign in again or contact the registrar.";

            return View(new StudentAttendanceViewModel
            {
                MinimumRequired = _policy.MinimumRequiredPercentage
            });
        }

        return View(new StudentAttendanceViewModel
        {
            Summary = await _attendanceService.GetStudentSummaryAsync(studentId, cancellationToken),
            MinimumRequired = _policy.MinimumRequiredPercentage
        });
    }
}