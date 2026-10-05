namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Materials;
using CampusConnect.Domain.Enums;

/// <summary>Study material queries.</summary>
public interface IMaterialRepository
{
    /// <summary>Courses the user may browse materials for.</summary>
    Task<IReadOnlyList<MaterialOfferingPick>> GetVisibleOfferingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Materials for one offering, filtered by the viewer's access.</summary>
    Task<IReadOnlyList<MaterialDto>> GetMaterialsAsync(
        Guid offeringId,
        Guid userId,
        IReadOnlyCollection<string> roles,
        string? search,
        MaterialType? type,
        CancellationToken cancellationToken = default);

    /// <summary>One material with its stored-file details, for the download action.</summary>
    Task<MaterialFileRecord?> GetFileAsync(
        Guid materialId,
        CancellationToken cancellationToken = default);

    /// <summary>True when the user is allowed to download this material.</summary>
    Task<bool> CanAccessAsync(
        Guid materialId,
        Guid userId,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default);

    /// <summary>True when the user teaches the offering the material belongs to.</summary>
    Task<bool> IsOwnerAsync(
        Guid materialId,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Records a new material.</summary>
    Task<Guid> AddAsync(MaterialWriteModel model, CancellationToken cancellationToken = default);

    /// <summary>Archives a material and returns the file details so it can be removed.</summary>
    Task<MaterialFileRecord?> ArchiveAsync(
        Guid materialId,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Increments the download counter. Best-effort, never blocks the download.</summary>
    Task RecordDownloadAsync(Guid materialId, CancellationToken cancellationToken = default);
}

/// <summary>The stored-file details of one material.</summary>
public sealed record MaterialFileRecord(
    Guid Id,
    string StoredFileName,
    string StorageFolder,
    string OriginalFileName,
    string ContentType,
    long SizeInBytes);

/// <summary>Entity-shaped payload for a new material.</summary>
public sealed class MaterialWriteModel
{
    public Guid OfferingId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public MaterialType Type { get; set; }
    public MaterialVisibility Visibility { get; set; }
    public string StoredFileName { get; set; } = null!;
    public string StorageFolder { get; set; } = null!;
    public string OriginalFileName { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long SizeInBytes { get; set; }
    public Guid UploadedById { get; set; }
}