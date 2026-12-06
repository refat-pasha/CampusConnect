namespace CampusConnect.Web.ViewModels.Scheduling;

using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.DTOs.Scheduling;
using CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Backs the schedule form. The offering and room pickers are loaded with the form so the
/// page renders complete without a second round trip.
/// </summary>
public sealed class ScheduleFormViewModel
{
    public ScheduleFormDto Form { get; set; } = new();

    /// <summary>
    /// The slot being edited, or null when creating one. The Edit link passes the id as a
    /// route value, so it must be carried through the model: reading the query string would
    /// yield null and silently turn every edit into a duplicate insert.
    /// </summary>
    public Guid? ScheduleId { get; set; }

    public IReadOnlyList<ScheduleOfferingOption> Offerings { get; set; } = [];

    public IReadOnlyList<ClassroomDto> Classrooms { get; set; } = [];
}