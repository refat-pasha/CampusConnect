namespace CampusConnect.Web.ViewModels.Reporting;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Enums;

/// <summary>Backing model for the audit trail viewer.</summary>
public sealed class AuditListViewModel
{
    public IReadOnlyList<AuditEntryDto> Items { get; init; } = [];

    public int TotalCount { get; init; }

    public int PageNumber { get; init; } = 1;

    public int TotalPages { get; init; }

    public string? Search { get; init; }

    /// <summary>Actions currently filtered on, so the chips can render as selected.</summary>
    public IReadOnlyCollection<AuditAction> ActiveActions { get; init; } = [];

    /// <summary>Per-action totals, shown on the filter chips.</summary>
    public IReadOnlyList<AuditActionCount> Counts { get; init; } = [];

    public string? CorrelationId { get; init; }

    public string? EntityName { get; init; }

    public bool IsFiltered =>
        !string.IsNullOrWhiteSpace(Search)
        || !string.IsNullOrWhiteSpace(CorrelationId)
        || !string.IsNullOrWhiteSpace(EntityName)
        || ActiveActions.Count > 0;
}