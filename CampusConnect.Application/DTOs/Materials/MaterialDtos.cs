namespace CampusConnect.Application.DTOs.Materials;

using System.ComponentModel.DataAnnotations;
using CampusConnect.Domain.Enums;

/// <summary>One material as it appears in a list.</summary>
public sealed class MaterialDto
{
    public Guid Id { get; init; }
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public MaterialType Type { get; init; }
    public MaterialVisibility Visibility { get; init; }
    public MaterialStatus Status { get; init; }

    /// <summary>The uploader's filename. Safe to show; never the on-disk name.</summary>
    public string FileName { get; init; } = string.Empty;

    public string ContentType { get; init; } = string.Empty;
    public long SizeInBytes { get; init; }
    public int DownloadCount { get; init; }
    public DateTime UploadedAt { get; init; }

    /// <summary>True when the signed-in user uploaded it, so they may manage it.</summary>
    public bool CanManage { get; init; }
}

/// <summary>
/// A teacher upload form. Deliberately carries no file: <c>IFormFile</c> is an ASP.NET type
/// and the Application layer must not depend on it. The controller opens the stream and
/// passes it to the service alongside the metadata, matching how assignment uploads work.
/// </summary>
public sealed class MaterialUploadFormDto
{
    [Required]
    public Guid OfferingId { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    public MaterialType Type { get; set; } = MaterialType.LectureNotes;

    public MaterialVisibility Visibility { get; set; } = MaterialVisibility.EnrolledOnly;
}

/// <summary>The file half of an upload, supplied by the controller.</summary>
public sealed record MaterialUploadFile(
    Stream Content,
    string FileName,
    string ContentType,
    long Length);

/// <summary>The browse screen: pick a course, see what is available.</summary>
public sealed class MaterialBrowsePageDto
{
    public IReadOnlyList<MaterialOfferingPick> Offerings { get; init; } = [];

    public IReadOnlyList<MaterialDto> Materials { get; init; } = [];

    public Guid? SelectedOfferingId { get; init; }

    public string? SearchTerm { get; init; }

    public MaterialType? TypeFilter { get; init; }

    /// <summary>Free-text search only matches title and description, never the stored path.</summary>
    public string ActiveSearch => string.IsNullOrWhiteSpace(SearchTerm) ? string.Empty : SearchTerm;

    public string ActiveType => TypeFilter?.ToString() ?? string.Empty;
}

/// <summary>A course the signed-in user can see materials for.</summary>
public sealed record MaterialOfferingPick(
    Guid Id,
    string CourseCode,
    string CourseTitle,
    string SectionCode,
    int MaterialCount);