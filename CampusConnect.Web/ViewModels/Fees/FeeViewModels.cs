namespace CampusConnect.Web.ViewModels.Fees;

using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Application.Interfaces.Repositories;

/// <summary>The finance ledger page: every fee sheet plus the collection summary.</summary>
public sealed class FeeLedgerViewModel
{
    public IReadOnlyList<FeeLedgerRowDto> Rows { get; init; } = [];

    public FeeSummaryDto Summary { get; init; } = new();

    public bool HasOverdue => Summary.OverdueCount > 0;
}

/// <summary>The scholarship award page: the pickers plus the form.</summary>
public sealed class ScholarshipAwardViewModel
{
    public IReadOnlyList<StudentFeeOptionDto> Students { get; init; } = [];

    public IReadOnlyList<ScholarshipOptionDto> Scholarships { get; init; } = [];

    public ScholarshipAwardFormDto Form { get; init; } = new();
}