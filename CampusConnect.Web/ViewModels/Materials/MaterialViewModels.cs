namespace CampusConnect.Web.ViewModels.Materials;

using CampusConnect.Application.DTOs.Materials;

/// <summary>The teacher upload page: the course pickers plus the form.</summary>
public sealed class MaterialUploadViewModel
{
    public IReadOnlyList<MaterialOfferingPick> Offerings { get; init; } = [];

    public Guid SelectedOfferingId { get; init; }

    public MaterialUploadFormDto Form { get; init; } = new();
}