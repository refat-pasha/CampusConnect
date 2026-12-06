namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Filter for the audit viewer. Every field is optional and they combine with AND.</summary>
public sealed class AuditQuery : PagedRequest
{
    /// <summary>Only these actions, when supplied.</summary>
    public IReadOnlyCollection<AuditAction>? Actions { get; init; }

    /// <summary>Restrict to one entity type, e.g. "Department".</summary>
    public string? EntityName { get; init; }

    /// <summary>Restrict to one record.</summary>
    public Guid? EntityId { get; init; }

    /// <summary>Restrict to one actor.</summary>
    public Guid? ActorId { get; init; }

    /// <summary>Restrict to one request.</summary>
    public string? CorrelationId { get; init; }

    public DateTime? FromUtc { get; init; }

    public DateTime? ToUtc { get; init; }
}

/// <summary>Counts by action, used for the filter chips above the viewer.</summary>
public sealed record AuditActionCount(AuditAction Action, int Count);

public interface IAuditRepository
{
    /// <summary>One page of audit rows, newest first.</summary>
    Task<PagedResult<AuditEntryDto>> GetPagedAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Every row a query matches, unpaged, for export. Capped by the caller.</summary>
    Task<IReadOnlyList<AuditEntryDto>> GetAllAsync(
        AuditQuery query,
        int maxRows,
        CancellationToken cancellationToken = default);

    /// <summary>Total rows matching each action, for the summary chips.</summary>
    Task<IReadOnlyList<AuditActionCount>> GetActionCountsAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Rows older than <paramref name="cutoff"/>, oldest first. Used by the retention job.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsOlderThanAsync(
        DateTime cutoff,
        int maxRows,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the given audit rows. The only supported path for deleting an audit entry; nothing
    /// else in the application calls it.
    /// </summary>
    Task DeleteByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}