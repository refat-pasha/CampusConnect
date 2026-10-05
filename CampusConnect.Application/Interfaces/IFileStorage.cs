namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Metadata describing a stored upload. Only the identifier is exposed to clients;
/// the physical path never leaves the infrastructure layer.
/// </summary>
/// <param name="StoredFileName">Randomised name on disk, e.g. "9f2a...-slide-01.pdf".</param>
public sealed record StoredFile(
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long SizeInBytes,
    string RelativePath);

/// <summary>
/// File storage abstraction. Files are written outside wwwroot and are only reachable
/// through an authorized controller action, so no executable path is ever exposed.
/// </summary>
public interface IFileStorage
{
    Task<StoredFile> SaveAsync(
        Stream stream,
        string originalFileName,
        string folder,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string storedFileName, string folder, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string storedFileName, string folder, CancellationToken cancellationToken = default);
}