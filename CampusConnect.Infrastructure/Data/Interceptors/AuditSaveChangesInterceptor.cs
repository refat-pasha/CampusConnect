using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.System;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusConnect.Infrastructure.Data.Interceptors;

/// <summary>
/// Stamps CreatedAt/UpdatedAt/CreatedBy/UpdatedBy on every tracked change, and writes an
/// <see cref="AuditLog"/> row for each one.
/// <para>
/// The audit half lives in an interceptor rather than as calls inside each service for one
/// reason: the trail is only evidence if it cannot be bypassed. A service that forgets to log
/// produces a silent gap, and a gap in an audit trail is indistinguishable from an absence of
/// wrongdoing. Writing here means the log entry and the change land in the same transaction —
/// if the change rolls back, so does its audit row.
/// </para>
/// <para>
/// Audit rows are excluded from auditing. Logging a log entry would otherwise double the table's
/// growth rate on every audited change and bury the events anyone actually needs to see.
/// </para>
/// </summary>
public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    /// <summary>
    /// Cap on the changed-field list. A row that touched every column would otherwise produce a
    /// string longer than the column storing it, and an unrelated bulk edit would start failing
    /// on the audit insert.
    /// </summary>
    private const int MaxRecordedFields = 25;

    private readonly ICurrentUser _currentUser;
    private readonly IRequestContext _requestContext;
    private readonly IDateTimeProvider _dateTimeProvider;

    public AuditSaveChangesInterceptor(
        ICurrentUser currentUser,
        IRequestContext requestContext,
        IDateTimeProvider dateTimeProvider)
    {
        _currentUser = currentUser;
        _requestContext = requestContext;
        _dateTimeProvider = dateTimeProvider;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyAuditFields(eventData.Context);
        WriteAuditRows(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditFields(eventData.Context);
        WriteAuditRows(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
    private void ApplyAuditFields(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = _dateTimeProvider.UtcNow;
        var userId = _currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = userId;
            }

            if (entry.State == EntityState.Modified && HasMeaningfulChange(entry))
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = userId;
            }
        }
    }

    /// <summary>
    /// True when at least one property other than the audit stamps itself has changed.
    /// Without this guard, every SaveChanges would rewrite UpdatedAt even when only a
    /// timestamp was being touched, producing misleading audit history.
    /// </summary>
    private static bool HasMeaningfulChange(EntityEntry<AuditableEntity> entry)
    {
        foreach (var property in entry.Properties)
        {
            if (property.Metadata.Name is nameof(AuditableEntity.UpdatedAt)
                or nameof(AuditableEntity.UpdatedBy))
            {
                continue;
            }

            if (property.IsModified && !Equals(property.CurrentValue, property.OriginalValue))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Adds one <see cref="AuditLog"/> row per tracked change. Rows are staged on the same
    /// context, so they share the caller's transaction and roll back with it.
    /// </summary>
    private void WriteAuditRows(DbContext? context)
    {
        if (context is not AppDbContext db)
        {
            return;
        }

        // Snapshot the entries first. Adding to the change tracker while enumerating it would
        // invalidate the enumerator, since the new audit rows are themselves tracked entries.
        var entries = db.ChangeTracker.Entries()
            .Where(e => e.Entity is not AuditLog)
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in entries)
        {
            var action = ResolveAction(entry);

            if (action is null)
            {
                continue;
            }

            db.AuditLogs.Add(NewRow(entry, action.Value));
        }
    }

    /// <summary>
    /// Classifies one tracked entry.
    /// <para>
    /// The soft-delete case is decided by what the entity IS, not by what state EF reports and not
    /// by interceptor ordering. EF runs <c>SavingChanges</c> interceptors in reverse registration
    /// order, so <c>SoftDeleteInterceptor</c> may not have converted a Remove() into an
    /// <c>IsDeleted</c> update by the time this runs. Classifying on entity type instead means a
    /// business deletion is recorded as <c>Deleted</c> and a genuine hard delete of a
    /// non-soft-deletable row as <c>HardDeleted</c>, whichever order the interceptors happen to run
    /// in. Getting this wrong files every deletion as a hard delete — a trail full of plausible
    /// rows describing the wrong event.
    /// </para>
    /// </summary>
    private static AuditAction? ResolveAction(EntityEntry entry)
    {
        // Entity type is the reliable signal: anything implementing ISoftDeletable is a business
        // record whose removal must be recoverable.
        var isSoftDeletable = entry.Entity is ISoftDeletable;

        if (entry.State == EntityState.Deleted)
        {
            return isSoftDeletable ? AuditAction.Deleted : AuditAction.HardDeleted;
        }

        // A row already flipped to IsDeleted — the case where SoftDeleteInterceptor did run first.
        if (entry.State == EntityState.Modified && entry.Entity is ISoftDeletable { IsDeleted: true })
        {
            return AuditAction.Deleted;
        }

        if (entry.State == EntityState.Added)
        {
            return AuditAction.Created;
        }

        if (entry.State == EntityState.Modified)
        {
            return AuditAction.Updated;
        }

        // Unchanged or Detached: nothing happened that an auditor needs to see.
        return null;
    }

    private AuditLog NewRow(EntityEntry entry, AuditAction action)
    {
        var changed = action is AuditAction.Created
            ? null
            : DescribeChangedFields(entry);

        return new AuditLog
        {
            Action = action,
            EntityName = entry.Metadata.ClrType.Name,
            EntityId = entry.Entity is BaseEntity entity ? entity.Id : Guid.Empty,

            // Resolved per row rather than cached: a background job writes with no actor, and a
            // long-lived scoped service must not carry one user's identity into another request.
            ActorId = _currentUser.UserId,
            ActorName = _currentUser.UserName,
            OccurredAt = _dateTimeProvider.UtcNow,
            CorrelationId = _requestContext.CorrelationId,
            IpAddress = _requestContext.IpAddress,
            Summary = DescribeSummary(entry, action),
            ChangedFields = changed
        };
    }

    /// <summary>
    /// Names the properties that actually differ. Returns null when nothing meaningful changed,
    /// so a save that only re-stamped a timestamp does not produce a misleading audit row.
    /// </summary>
    private static string? DescribeChangedFields(EntityEntry entry)
    {
        var names = new List<string>();

        foreach (var property in entry.Properties)
        {
            // Audit stamps are written by this same interceptor, so they are never the reason
            // a row is considered changed.
            if (property.Metadata.Name is nameof(AuditableEntity.UpdatedAt)
                or nameof(AuditableEntity.UpdatedBy))
            {
                continue;
            }

            if (property.IsModified && !Equals(property.CurrentValue, property.OriginalValue))
            {
                names.Add(property.Metadata.Name);
            }
        }

        if (names.Count == 0)
        {
            return null;
        }

        if (names.Count > MaxRecordedFields)
        {
            return string.Join(", ", names.Take(MaxRecordedFields))
                   + $" (+{names.Count - MaxRecordedFields} more)";
        }

        return string.Join(", ", names);
    }

    /// <summary>
    /// A short human-readable line. Intentionally generic rather than a before/after diff: a
    /// value snapshot in an audit table is a second copy of the data, and one that goes stale
    /// the moment a field is renamed. The changed-field list plus the correlation id is enough
    /// to find the detail in the logs.
    /// </summary>
    private static string DescribeSummary(EntityEntry entry, AuditAction action)
    {
        var name = entry.Metadata.ClrType.Name;
        var id = entry.Entity is BaseEntity entity ? entity.Id : Guid.Empty;

        return action switch
        {
            AuditAction.Created => $"Created {name}",
            AuditAction.Updated => $"Updated {name}",
            AuditAction.Deleted => $"Deleted {name}",
            AuditAction.HardDeleted => $"Hard-deleted {name}",
            _ => $"{action} {name} ({id})"
        };
    }
}
