namespace CampusConnect.Web.ViewModels;

/// <summary>
/// View model backing the home page. Deliberately a real type rather than ViewBag so
/// the view is compiled and its shape is discoverable.
/// </summary>
public class HomeViewModel
{
    public string ApplicationName { get; init; } = "CampusConnect";

    public string Environment { get; init; } = "Development";

    public DateTime ServerTimeUtc { get; init; } = DateTime.UtcNow;

    /// <summary>Current build phase, shown as a badge in the page header.</summary>
    public string Phase { get; init; } = "Phase 1 · Foundation";
}