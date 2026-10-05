namespace CampusConnect.Application.Interfaces;

using CampusConnect.Domain.Enums;

/// <summary>
/// Records who changed what. Implemented in Infrastructure as a SaveChanges interceptor, so a
/// service cannot forget to call it — the trail is produced by the same commit that made the
/// change, which is the only ordering in which it is trustworthy.
/// </summary>
public interface IAuditWriter
{
    /// <summary>Records a single action against one entity.</summary>
    void Record(
        AuditAction action,
        string entityName,
        Guid entityId,
        string? summary = null,
        IReadOnlyCollection<string>? changedFields = null);

    /// <summary>
    /// Records an action that has no entity row behind it, such as a login attempt.
    /// </summary>
    void RecordEvent(
        AuditAction action,
        string entityName,
        string? summary = null);
}

/// <summary>A single audit row, as projected for the viewer and the CSV export.</summary>
public sealed record AuditEntryDto(
    Guid Id,
    string Action,
    string EntityName,
    Guid EntityId,
    string? ActorName,
    Guid? ActorId,
    DateTime OccurredAt,
    string? IpAddress,
    string? CorrelationId,
    string? Summary,
    string? ChangedFields);