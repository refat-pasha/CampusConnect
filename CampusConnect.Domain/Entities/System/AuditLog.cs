namespace CampusConnect.Domain.Entities.System;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// One recorded change to a business record: who did it, to what, when, and from where.
/// <para>
/// Deliberately extends <see cref="BaseEntity"/> rather than <see cref="AuditableEntity"/>.
/// The audit interceptor stamps every <c>AuditableEntity</c> on save, so an audit row that were
/// itself auditable would generate another audit row on every insert — infinite recursion, and a
/// table that grows by two rows for every change it is supposed to record.
/// </para>
/// <para>
/// It also does not implement <see cref="ISoftDeletable"/>, so there is no query filter hiding
/// rows and no soft delete: an audit trail that can hide or erase its own entries is not
/// evidence. Rows are aged out only by the retention job, which is itself an audited action.
/// </para>
/// </summary>
public class AuditLog : BaseEntity, IImmutableHistory
{
    /// <summary>What happened.</summary>
    public AuditAction Action { get; set; }

    /// <summary>CLR name of the entity that changed, e.g. "Department".</summary>
    public string EntityName { get; set; } = null!;

    /// <summary>Primary key of the affected row. Not a foreign key, deliberately.</summary>
    public Guid EntityId { get; set; }

    /// <summary>
    /// Acting user. A plain id, not a navigation: the Identity user lives in Infrastructure,
    /// which Domain must not reference. Nullable because a login failure has no resolved user,
    /// and a record must survive the deletion of the account that made it.
    /// </summary>
    public Guid? ActorId { get; set; }

    /// <summary>
    /// Actor's name captured at the time of the action. Denormalised on purpose — an audit view
    /// that showed only an id would be unreadable the moment a user account was removed.
    /// </summary>
    public string? ActorName { get; set; }

    /// <summary>When the change was committed (UTC).</summary>
    public DateTime OccurredAt { get; set; }

    /// <summary>
    /// Links every row written by one request to the logs and the error page, so a user-reported
    /// failure can be traced to the exact statements it performed.
    /// </summary>
    public string? CorrelationId { get; set; }

    /// <summary>Client IP. Null for background jobs, which have no caller.</summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// Short human summary, e.g. "Renamed CS301 to Advanced Databases". Optional: a role change
    /// with no field-level detail still records who and when.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>Names of the properties that changed, comma separated.</summary>
    public string? ChangedFields { get; set; }
}