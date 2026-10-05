namespace CampusConnect.Web.Models;

/// <summary>Data shown on the friendly error page.</summary>
public class ErrorViewModel
{
    /// <summary>
    /// Reference shown to the user so support can find the matching log entries.
    /// Stack traces are never exposed.
    /// </summary>
    public string? CorrelationId { get; init; }

    public string? RequestId { get; init; }

    /// <summary>
    /// True only in Development, where showing the trace id helps debugging.
    /// Stack traces are never rendered in any environment.
    /// </summary>
    public bool ShowRequestId { get; init; }
}