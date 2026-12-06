namespace CampusConnect.Tests.Unit.Web;

using CampusConnect.Web.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;
using Xunit;

/// <summary>
/// Regression guard for the root URL.
/// <para>
/// The root URL used to render Views/Home/Index.cshtml — a static Phase 1 page whose KPI tiles
/// were hardcoded em-dashes reading "Seeded in Phase 3". Phase 12 built the real role-scoped
/// dashboard at /Dashboard, but the front door was never moved, so every login landed on the
/// placeholder and looked like a system with no data. Found while taking screenshots, not by a
/// test: nothing asserted what the root URL actually served.
/// </para>
/// </summary>
public class RootUrlRedirectTests
{

    /// <summary>
    /// A signed-in user landing on / must reach their dashboard, not a static placeholder.
    /// <para>
    /// Driven through the controller rather than an HTTP login POST, because signing in over HTTP
    /// needs a scraped antiforgery token and this test is about which view the root URL chooses —
    /// not about the login form. <c>User.Identity.IsAuthenticated</c> is stubbed directly, which
    /// is exactly the branch under test.
    /// </para>
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RootUrl_ShouldChooseDashboardOrHomePage_BasedOnAuthentication(bool isAuthenticated)
    {
        var controller = new CampusConnect.Web.Controllers.HomeController(
            NullLogger<HomeController>.Instance);

        var identity = new ClaimsIdentity(
            isAuthenticated ? [new Claim(ClaimTypes.Name, "tester")] : [],
            isAuthenticated ? CookieAuthenticationDefaults.AuthenticationScheme : null!);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };

        var result = controller.Index();

        if (isAuthenticated)
        {
            var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;

            redirect.ControllerName.Should().Be("Dashboard");
            redirect.ActionName.Should().Be("Index");
        }
        else
        {
            // Anonymous visitors still get the public home page rather than a redirect loop.
            result.Should().BeOfType<ViewResult>();
        }
    }

    /// <summary>
    /// The placeholder page must not be reachable as the signed-in landing screen. Guards the
    /// specific regression: /Dashboard exists, but / still rendered the static Phase 1 view.
    /// </summary>
    [Fact]
    public void HomeIndexView_ShouldNotBeUsedAsTheSignedInLandingPage()
    {
        var controller = new CampusConnect.Web.Controllers.HomeController(
            NullLogger<HomeController>.Instance);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.Name, "tester")],
                    CookieAuthenticationDefaults.AuthenticationScheme))
            }
        };

        controller.Index().Should().NotBeOfType<ViewResult>(
            "the authenticated root URL must redirect to /Dashboard, not render Views/Home/Index");
    }
}