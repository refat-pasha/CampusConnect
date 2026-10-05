using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Entities.System;

/// <summary>
/// Outcome of a background job execution, kept for troubleshooting Hangfire failures.
/// Uses a deterministic Guid generated at runtime because this type has a natural key
/// (JobId) rather than a surrogate identity.
/// </summary>
public class BackgroundJobLog : SystemEntity
{
    public Guid JobId { get; set; } = Guid.NewGuid();

    public string JobName { get; set; } = null!;

    public string Status { get; set; } = "Started";

    public DateTime StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? ErrorMessage { get; set; }
}