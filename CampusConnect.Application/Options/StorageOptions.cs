namespace CampusConnect.Application.Options;

/// <summary>Where uploads are written and which file types are accepted.</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// Root folder for uploads. Deliberately outside wwwroot so files are never
    /// served by the static file middleware.
    /// </summary>
    public string RootPath { get; set; } = "storage";

    /// <summary>Maximum upload size in megabytes.</summary>
    public int MaxFileSizeInMb { get; set; } = 20;

    /// <summary>Permitted lowercase extensions, e.g. ".pdf".</summary>
    public string[] AllowedExtensions { get; set; } =
    [
        ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx",
        ".png", ".jpg", ".jpeg", ".gif", ".txt", ".zip"
    ];

    public long MaxFileSizeInBytes => (long)MaxFileSizeInMb * 1024 * 1024;
}