namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Reads the audit trail.
/// <para>
/// Ordering is always <c>OccurredAt desc, then Id desc</c>. OccurredAt alone is not unique — many
/// rows share a timestamp within one SaveChanges — and an unstable order makes paging drop and
/// duplicate rows as the user clicks through, which in an audit log reads as missing evidence.
/// </para>
/// </summary>
public sealed class AuditRepository(AppDbContext db) : IAuditRepository
{
    public async Task<PagedResult<AuditEntryDto>> GetPagedAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
    {
        var filtered = Apply(db.AuditLogs.AsNoTracking(), query);

        var total = await filtered.CountAsync(cancellationToken);

        var items = await filtered
            .OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.Id)
            .Skip(query.Skip)
            .Take(query.PageSizeSafe)
            .Select(Project)
            .ToListAsync(cancellationToken);

        return PagedResult<AuditEntryDto>.From(items, total, query);
    }

    public async Task<IReadOnlyList<AuditEntryDto>> GetAllAsync(
        AuditQuery query,
        int maxRows,
        CancellationToken cancellationToken = default)
    {
        // Clamped again here, not only at the call site: this is the method that streams an
        // unbounded table to a user's browser, so the guard belongs on the way out.
        var limit = Math.Clamp(maxRows, 1, 50_000);

        return await Apply(db.AuditLogs.AsNoTracking(), query)
            .OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.Id)
            .Take(limit)
            .Select(Project)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditActionCount>> GetActionCountsAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
    {
        // Counts ignore the action filter itself, so the chips keep showing every action's total
        // even while one action is selected. Otherwise selecting "Created" would hide the other
        // tabs and the viewer would look like there is nothing else to see.
        var counts = await Apply(db.AuditLogs.AsNoTracking(), query, ignoreActionFilter: true)
            .GroupBy(x => x.Action)
            .Select(g => new { Action = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return counts
            .Select(c => new AuditActionCount(c.Action, c.Count))
            .OrderByDescending(c => c.Count)
            .ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetIdsOlderThanAsync(
        DateTime cutoff,
        int maxRows,
        CancellationToken cancellationToken = default)
    {
        // Only ids are selected, and in batches. The retention job deletes in chunks so it never
        // holds a lock on the whole table or exhausts memory on a large backlog.
        var limit = Math.Clamp(maxRows, 1, 10_000);

        return await db.AuditLogs
            .AsNoTracking()
            .Where(x => x.OccurredAt < cutoff)
            .OrderBy(x => x.OccurredAt)
            .Select(x => x.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }
    public async Task DeleteByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return;
        }

        // ExecuteDelete rather than loading each row: this runs against the oldest slice of an
        // ever-growing table, and materialising thousands of tracked entities only to issue
        // DELETEs is the slow way to do work the database can do in one statement.
        //
        // ExecuteDelete bypasses the change tracker, so the audit interceptor does not see these
        // removals. That is intentional — recording every deleted audit row would double the
        // write volume and bury the entries that matter — and the purge writes its own summary
        // entry through AuditWriter instead.
        await db.AuditLogs
            .Where(x => ids.Contains(x.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Builds the filter. Action names arrive as a collection from the query string, so they are
    /// matched against a whitelist of enum values rather than cast from the raw string — an
    /// unrecognised value would otherwise throw a cast exception on a user-facing filter.
    /// </summary>
    private static IQueryable<Domain.Entities.System.AuditLog> Apply(
        IQueryable<Domain.Entities.System.AuditLog> source,
        AuditQuery query,
        bool ignoreActionFilter = false)
    {
        if (!ignoreActionFilter && query.Actions is { Count: > 0 } actions)
        {
            source = source.Where(x => actions.Contains(x.Action));
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            var name = query.EntityName.Trim();
            source = source.Where(x => x.EntityName == name);
        }

        if (query.EntityId is { } entityId && entityId != Guid.Empty)
        {
            source = source.Where(x => x.EntityId == entityId);
        }

        if (query.ActorId is { } actorId && actorId != Guid.Empty)
        {
            source = source.Where(x => x.ActorId == actorId);
        }

        if (!string.IsNullOrWhiteSpace(query.CorrelationId))
        {
            var correlation = query.CorrelationId.Trim();
            source = source.Where(x => x.CorrelationId == correlation);
        }

        if (query.FromUtc is { } from)
        {
            source = source.Where(x => x.OccurredAt >= from);
        }

        if (query.ToUtc is { } to)
        {
            source = source.Where(x => x.OccurredAt <= to);
        }

        // Free-text search across the fields an auditor would actually type into. Every operand
        // is a parameterised literal, so the term never becomes part of the SQL text.
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();

            source = source.Where(x =>
                x.EntityName.Contains(term) ||
                (x.ActorName != null && x.ActorName.Contains(term)) ||
                (x.Summary != null && x.Summary.Contains(term)) ||
                (x.CorrelationId != null && x.CorrelationId.Contains(term)));
        }

        return source;
    }

    /// <summary>
    /// The DTO shape the viewer and CSV export share. Declared as a selector rather than
    /// projected inside the repository so both read paths cannot drift apart.
    /// </summary>
    private static readonly Expression<Func<Domain.Entities.System.AuditLog, AuditEntryDto>> Project =
        row => new AuditEntryDto(
            row.Id,
            row.Action.ToString(),
            row.EntityName,
            row.EntityId,
            row.ActorName,
            row.ActorId,
            row.OccurredAt,
            row.IpAddress,
            row.CorrelationId,
            row.Summary,
            row.ChangedFields);
}