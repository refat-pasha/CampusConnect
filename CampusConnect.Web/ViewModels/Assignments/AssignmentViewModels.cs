namespace CampusConnect.Web.ViewModels.Assignments;

using CampusConnect.Application.DTOs.Assignments;
using CampusConnect.Application.Interfaces.Repositories;

/// <summary>The teacher's assignment list. Carries the clock so the view does not read it.</summary>
public sealed class AssignmentIndexViewModel
{
    public IReadOnlyList<AssignmentDto> Assignments { get; set; } = [];

    /// <summary>Local time the list was rendered at, used for the countdown text.</summary>
    public DateTime Now { get; set; }
}

/// <summary>The create/edit form plus the offerings a teacher may choose from.</summary>
public sealed class AssignmentFormViewModel
{
    public AssignmentFormDto Form { get; set; } = new();

    public IReadOnlyList<AssignmentOfferingOption> Offerings { get; set; } = [];
}