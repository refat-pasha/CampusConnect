namespace CampusConnect.Application.Services.Reporting;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Result of a retention run, reported rather than thrown.</summary>
public sealed record RetentionResult(int Examined, int Removed, DateTime Cutoff, bool Complete);

public interface IAuditService
{
    /// <summary>One page of the audit trail.</summary>
    Task<PagedResult<AuditEntryDto>> GetPagedAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Per-action totals for the filter chips.</summary>
    Task<IReadOnlyList<AuditActionCount>> GetActionCountsAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports the matching rows as CSV and records the export in the trail. Exporting the audit
    /// log is itself auditable: someone bulk-reading the trail is exactly what an auditor wants
    /// to notice.
    /// </summary>
    Task<byte[]> ExportCsvAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes audit rows older than <paramref name="retentionDays"/>.
    /// </summary>
    Task<RetentionResult> PurgeOlderThanAsync(
        int retentionDays,
        CancellationToken cancellationToken = default);
}
/// <summary>
/// Serves the audit trail and enforces its retention.
/// <para>
/// Reads carry no ownership filter. The trail deliberately does not scope itself to the caller:
/// an audit viewer that showed you only your own actions would be useless, which is why the gate
/// is the <c>ViewAudit</c> policy on the controller and nothing here.
/// </para>
/// </summary>
public sealed class AuditService(
    IAuditRepository repository,
    IAuditWriter auditWriter,
    IUnitOfWork unitOfWork,
    ICsvExporter csvExporter,
    IDateTimeProvider clock) : IAuditService
{
    /// <summary>
    /// Ceiling on one export. An audit table grows without bound, and an unbounded export is a
    /// way to exhaust server memory from a single browser request.
    /// </summary>
    public const int MaxExportRows = 50_000;

    /// <summary>Rows examined per purge batch, to keep each transaction short.</summary>
    private const int PurgeBatchSize = 2_000;

    /// <summary>
    /// Shortest retention permitted. A caller passing 0 must not be able to delete the entire
    /// trail by accident, so the floor is enforced here rather than trusted from the action.
    /// </summary>
    private const int MinRetentionDays = 30;

    private static readonly IReadOnlyList<CsvColumn<AuditEntryDto>> ExportColumns =
    [
        new("Timestamp (UTC)", r => CsvExporter.Date(r.OccurredAt)),
        new("Action", r => r.Action),
        new("Entity", r => r.EntityName),
        new("EntityId", r => r.EntityId.ToString()),
        new("Actor", r => r.ActorName ?? "(system)"),
        new("ActorId", r => r.ActorId?.ToString()),
        new("IP address", r => r.IpAddress),
        new("CorrelationId", r => r.CorrelationId),
        new("Summary", r => r.Summary),
        new("Changed fields", r => r.ChangedFields)
    ];

    public Task<PagedResult<AuditEntryDto>> GetPagedAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
        => repository.GetPagedAsync(query, cancellationToken);

    public Task<IReadOnlyList<AuditActionCount>> GetActionCountsAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
        => repository.GetActionCountsAsync(query, cancellationToken);

    public async Task<byte[]> ExportCsvAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = await repository.GetAllAsync(query, MaxExportRows, cancellationToken);

        // Exporting the trail is itself auditable: someone bulk-reading it is exactly what an
        // auditor wants to be able to notice.
        auditWriter.RecordEvent(
            AuditAction.Exported,
            "AuditLog",
            $"Exported {rows.Count:N0} audit rows to CSV.");

        return csvExporter.Export(rows, ExportColumns);
    }

    public async Task<RetentionResult> PurgeOlderThanAsync(
        int retentionDays,
        CancellationToken cancellationToken = default)
    {
        // Clamped rather than rejected: a scheduled job with a misconfigured value should keep a
        // month of evidence rather than refuse to run and leave the table growing forever.
        var days = Math.Max(retentionDays, MinRetentionDays);

        var cutoff = clock.UtcNow.AddDays(-days);

        var removed = 0;
        var examined = 0;
        var complete = false;

        // Batched. One statement across the whole table would hold locks long enough to block
        // the application, because an audit row is written on every save.
        while (!complete)
        {
            var ids = await repository.GetIdsOlderThanAsync(cutoff, PurgeBatchSize, cancellationToken);

            examined += ids.Count;

            if (ids.Count == 0)
            {
                complete = true;
                break;
            }

            await repository.DeleteByIdsAsync(ids, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            removed += ids.Count;

            // A short batch means the backlog is exhausted.
            complete = ids.Count < PurgeBatchSize;
        }

        if (removed > 0)
        {
            // The purge is the one operation that destroys evidence, so it records itself.
            // Written after the fact, since a row recording it would otherwise be a candidate
            // for the next purge.
            auditWriter.RecordEvent(
                AuditAction.Deleted,
                "AuditLog",
                $"Retention purge removed {removed:N0} audit rows older than {cutoff:yyyy-MM-dd}.");
        }

        return new RetentionResult(examined, removed, cutoff, complete);
    }
}