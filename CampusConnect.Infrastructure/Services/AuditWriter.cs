namespace CampusConnect.Infrastructure.Services;

using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.System;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Records actions that have no tracked entity change behind them — a login attempt, a CSV or
/// PDF export, a retention purge.
/// <para>
/// These events matter to an auditor precisely because nothing in the business tables changed,
/// which is exactly why the change-tracking interceptor cannot see them. Rows are written and
/// committed immediately rather than staged, since the caller may never call SaveChanges: an
/// export is a read, and read paths do not save.
/// </para>
/// </summary>
public sealed class AuditWriter(
    AppDbContext db,
    ICurrentUser currentUser,
    IRequestContext requestContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<AuditWriter> logger) : IAuditWriter
{
    public void Record(
        AuditAction action,
        string entityName,
        Guid entityId,
        string? summary = null,
        IReadOnlyCollection<string>? changedFields = null)
        => Write(action, entityName, entityId, summary, changedFields);

    public void RecordEvent(AuditAction action, string entityName, string? summary = null)
        => Write(action, entityName, Guid.Empty, summary, null);

    private void Write(
        AuditAction action,
        string entityName,
        Guid entityId,
        string? summary,
        IReadOnlyCollection<string>? changedFields)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Action = action,
            // Not null: every caller supplies one. Coalesced rather than asserted so a future caller
            // passing null fails here, visibly, instead of writing a row that violates NOT NULL.
            EntityName = Truncate(entityName, 120) ?? "Unknown",
            EntityId = entityId,
            ActorId = currentUser.UserId,
            ActorName = currentUser.UserName,
            OccurredAt = dateTimeProvider.UtcNow,
            CorrelationId = requestContext.CorrelationId,
            IpAddress = Truncate(requestContext.IpAddress, 45),
            Summary = Truncate(summary, 500),
            ChangedFields = changedFields is null ? null : Truncate(string.Join(", ", changedFields), 1000)
        });

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            // An audit failure must not take down the operation the user actually asked for.
            // Losing one trail row is bad; refusing to let a registrar publish results because
            // the audit insert failed is worse. The failure is logged loudly instead.
            logger.LogError(
                ex,
                "Failed to write audit row for {Action} on {EntityName}. The originating " +
                "operation continued, so this action is absent from the trail.",
                action,
                entityName);
        }
    }

    /// <summary>
    /// Clips a value to its column length. Audit input is partly attacker-influenced (a
    /// user name, an IP), and an over-length value would otherwise surface as a database
    /// truncation error inside the operation being audited.
    /// </summary>
    private static string? Truncate(string? value, int maxLength)
        => value is not null && value.Length > maxLength ? value[..maxLength] : value;
}