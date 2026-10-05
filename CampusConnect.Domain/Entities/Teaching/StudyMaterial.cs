namespace CampusConnect.Domain.Entities.Teaching;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// A downloadable resource attached to a course offering: lecture notes, a past paper, a reader.
/// </summary>
/// <remarks>
/// The file itself lives outside <c>wwwroot</c> under a randomised name held in
/// <see cref="StoredFileName"/>; only this record's id is ever exposed. That is what keeps a
/// stored path unreachable by a direct URL — there is no URL that maps to the disk path.
/// <para>
/// Soft-deletable: withdrawing material hides it without destroying the record that it existed,
/// which matters when a set of notes has to be corrected after a student reports an error.
/// </para>
/// </remarks>
public class StudyMaterial : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public MaterialType Type { get; set; } = MaterialType.Other;

    public MaterialVisibility Visibility { get; set; } = MaterialVisibility.EnrolledOnly;

    public MaterialStatus Status { get; set; } = MaterialStatus.Published;

    /// <summary>Randomised name on disk. Never shown to a client and never used in a URL.</summary>
    public string StoredFileName { get; set; } = null!;

    /// <summary>Folder under the storage root, e.g. "materials".</summary>
    public string StorageFolder { get; set; } = null!;

    /// <summary>
    /// The name the uploader gave the file. Shown in the UI so a download can be recognisable
    /// once it arrives in the download folder.
    /// </summary>
    public string OriginalFileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public long SizeInBytes { get; set; }

    /// <summary>How many times it has been downloaded. Popularity signal for teachers.</summary>
    public int DownloadCount { get; set; }

    /// <summary>
    /// The login that uploaded the material. Stored as the account id, not the teacher record
    /// id, so "can this teacher manage it" is a direct comparison rather than a join.
    /// </summary>
    public Guid UploadedById { get; set; }

    public Academics.CourseOffering Offering { get; set; } = null!;
}