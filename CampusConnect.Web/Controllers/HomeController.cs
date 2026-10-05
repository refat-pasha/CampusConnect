using System.Diagnostics;
using CampusConnect.Web.Middleware;
using CampusConnect.Web.Models;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger) => _logger = logger;

    /// <summary>
    /// Sends signed-in users to their real dashboard.
    /// <para>
    /// This used to render Views/Home/Index.cshtml, a static Phase 1 page whose KPI tiles were
    /// hardcoded em-dashes reading "Seeded in Phase 3". Phase 12 built the real role-scoped
    /// dashboard at /Dashboard, but the root URL was never moved, so every login landed on the
    /// placeholder and the finished work was invisible. A dead page left at the front door is
    /// worse than a missing one: it looks like the system has no data.
    /// </para>
    /// </summary>
    public IActionResult Index()
    {
        // Anonymous visitors get the marketing/home page; authenticated ones get their dashboard.
        // Checked rather than assumed, so signing in does not leave a stale "signed out" page.
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return View(new HomeViewModel
        {
            Environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development"
        });
    }

    /// <summary>
    /// Renders the friendly error page. The correlation id links the message the user
    /// sees to the exact entries in the Serilog log and audit trail.
    /// </summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var correlationId = CorrelationIdMiddleware.GetCorrelationId(HttpContext);

        _logger.LogWarning("Error page rendered. CorrelationId={CorrelationId}", correlationId);

        Response.StatusCode = StatusCodes.Status500InternalServerError;

        return View(new ErrorViewModel
        {
            CorrelationId = correlationId,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            ShowRequestId = HttpContext.RequestServices
                .GetRequiredService<IWebHostEnvironment>()
                .IsDevelopment()
        });
    }
}
