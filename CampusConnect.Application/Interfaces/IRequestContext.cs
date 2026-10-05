namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Ambient information about the current request that is not part of the caller's identity.
/// <para>
/// Separate from <see cref="ICurrentUser"/> because the two answer different questions: who is
/// acting, versus where the call came from. Audit rows need both, and only the Web layer can
/// supply the transport details.
/// </para>
/// </summary>
public interface IRequestContext
{
    /// <summary>Client IP, or null outside a web request (background jobs, seeding).</summary>
    string? IpAddress { get; }

    /// <summary>
    /// Id shared by every row written during this request. Matches the id in the logs and on
    /// the error page, so a user-reported failure traces to the exact statements it performed.
    /// </summary>
    string? CorrelationId { get; }

    /// <summary>True when there is an actual HTTP request behind this context.</summary>
    bool IsAvailable { get; }
}