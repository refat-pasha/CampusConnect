namespace CampusConnect.Application.DTOs.Analytics;

/// <summary>The visual form a chart series should take.</summary>
public enum ChartKind
{
    Bar = 1,
    Doughnut = 2,
    Line = 3
}

/// <summary>One labelled value in a chart series.</summary>
public sealed class ChartPoint
{
    public string Label { get; init; } = string.Empty;

    public decimal Value { get; init; }

    /// <summary>Optional secondary value, used by the line chart for a running total.</summary>
    public decimal? SecondaryValue { get; init; }
}

/// <summary>
/// A chart widget. Carries its own id so the view can bind a canvas and the script can find it
/// again without relying on element order, which breaks as soon as a widget is conditionally
/// hidden.
/// </summary>
public sealed class ChartModel
{
    public string Id { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public ChartKind Kind { get; init; } = ChartKind.Bar;

    public IReadOnlyList<ChartPoint> Points { get; init; } = Array.Empty<ChartPoint>();

    /// <summary>Shown instead of an empty canvas when there is nothing to plot.</summary>
    public string? EmptyMessage { get; init; }

    /// <summary>
    /// A chart with no points renders its empty message rather than an axis pair around
    /// nothing. Chart.js will happily draw a blank grid for an empty dataset, which reads as a
    /// broken widget rather than as "no data yet".
    /// </summary>
    public bool IsEmpty => Points.Count == 0;
}

/// <summary>
/// A single headline figure. <see cref="Tone"/> is deliberately a loose string rather than an
/// enum: it maps straight onto a CSS modifier class, so the view needs no switch statement and
/// an unrecognised value degrades to neutral styling instead of throwing.
/// </summary>
public sealed class KpiTile
{
    public string Label { get; init; } = string.Empty;

    public string Value { get; init; } = string.Empty;

    public string? Detail { get; init; }

    /// <summary>One of: neutral, success, warning, danger, info.</summary>
    public string Tone { get; init; } = "neutral";

    public string? Icon { get; init; }
}

/// <summary>An item with a deadline, shown in the dashboard's upcoming list.</summary>
public sealed class UpcomingItemDto
{
    public string Title { get; init; } = string.Empty;

    public string? Subtitle { get; init; }

    public DateTime DueAt { get; init; }

    /// <summary>Assignment, exam, fee or class. Used to badge and sort the list.</summary>
    public string Kind { get; init; } = string.Empty;

    public string? Url { get; init; }

    public bool IsOverdue { get; init; }
}