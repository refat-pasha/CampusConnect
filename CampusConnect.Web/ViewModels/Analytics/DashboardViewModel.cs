namespace CampusConnect.Web.ViewModels.Analytics;

using CampusConnect.Application.DTOs.Analytics;
using CampusConnect.Application.Services.Analytics;
using System.Text.Json;

/// <summary>A chart prepared for rendering: the model plus its pre-serialised payload.</summary>
public sealed class DashboardChartViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public ChartKind Kind { get; init; }

    public bool IsEmpty { get; init; }

    public string? EmptyMessage { get; init; }

    /// <summary>
    /// Series data serialised once on the server. The script reads this from a
    /// <c>application/json</c> script tag, which means labels containing quotes or angle
    /// brackets cannot break out into markup — the failure mode of hand-writing a JS array
    /// literal into a view.
    /// </summary>
    public string Json { get; init; } = "[]";

    /// <summary>True when the series carries a second value, e.g. attended against held.</summary>
    public bool HasSecondaryValue { get; init; }
}

/// <summary>Backing model for the single role-aware dashboard view.</summary>
public sealed class DashboardViewModel
{
    public DashboardDto Dashboard { get; init; } = new();

    public string Title => Dashboard.Title;

    public string? ScopeNote => Dashboard.ScopeNote;

    public IReadOnlyList<KpiTile> Tiles => Dashboard.Tiles;

    public IReadOnlyList<UpcomingItemDto> Upcoming => Dashboard.Upcoming;

    /// <summary>True when there is no data at all, so the view shows one empty state.</summary>
    public bool IsEmpty => Dashboard.IsEmpty;

    public IReadOnlyList<DashboardChartViewModel> Charts =>
        Dashboard.Charts.Select(Project).ToList();

    /// <summary>
    /// Converts a chart model into its renderable form. A chart with a single point is still
    /// emitted, because suppressing it would hide the fact that data exists.
    /// </summary>
    private static DashboardChartViewModel Project(ChartModel chart) => new()
    {
        Id = chart.Id,
        Title = chart.Title,
        Kind = chart.Kind,
        IsEmpty = chart.IsEmpty,
        EmptyMessage = chart.EmptyMessage,
        HasSecondaryValue = chart.Points.Any(p => p.SecondaryValue is not null),
        Json = JsonSerializer.Serialize(chart.Points.Select(p => new
        {
            label = p.Label,
            value = p.Value,
            secondary = p.SecondaryValue
        }))
    };
}