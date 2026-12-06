using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Options;
using Microsoft.Extensions.Options;

// InvalidFileException is in the IO namespace but not in the implicit usings set.
using InvalidFileException = System.IO.InvalidDataException;

namespace CampusConnect.Infrastructure.Services;

/// <summary>
/// Writes uploads to a root folder outside wwwroot, using a randomised file name so a
/// stored file can never be guessed or executed from a direct URL. Files are served only
/// through an authorized controller action.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly StorageOptions _options;

    public LocalFileStorage(IOptions<StorageOptions> options) => _options = options.Value;

    public async Task<StoredFile> SaveAsync(
        Stream stream,
        string originalFileName,
        string folder,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();

        if (!_options.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidFileExtensionException(extension);
        }

        if (stream.CanSeek && stream.Length > _options.MaxFileSizeInBytes)
        {
            throw new InvalidFileException(
                $"File exceeds the {_options.MaxFileSizeInMb} MB limit.");
        }

        // Organisation: uploads/{folder}/{yyyy}/{MM}/
        var relativeDirectory = Path.Combine(folder, DateTime.UtcNow.Year.ToString(),
            DateTime.UtcNow.Month.ToString("00"));

        var absoluteDirectory = Path.Combine(_options.RootPath, relativeDirectory);
        Directory.CreateDirectory(absoluteDirectory);

        // Randomised name: never trust client-supplied file names on disk.
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var absolutePath = Path.Combine(absoluteDirectory, storedFileName);

        await using (var fileStream = new FileStream(
            absolutePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await stream.CopyToAsync(fileStream, cancellationToken);
        }

        var size = new FileInfo(absolutePath).Length;

        return new StoredFile(
            storedFileName,
            Path.GetFileName(originalFileName),
            GetContentType(extension),
            size,
            Path.Combine(relativeDirectory, storedFileName).Replace('\\', '/'));
    }

    public Task<Stream?> OpenReadAsync(
        string storedFileName,
        string folder,
        CancellationToken cancellationToken = default)
    {
        var path = ResolveSafePath(folder, storedFileName);

        if (path is null || !File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteAsync(
        string storedFileName,
        string folder,
        CancellationToken cancellationToken = default)
    {
        var path = ResolveSafePath(folder, storedFileName);

        if (path is null || !File.Exists(path))
        {
            return Task.FromResult(false);
        }

        File.Delete(path);
        return Task.FromResult(true);
    }

    /// <summary>
    /// Resolves the on-disk path for a stored file name, or null when it cannot be found or
    /// would escape the storage root.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>SaveAsync</c> writes to <c>folder/yyyy/MM/</c> to keep directories small, but a
    /// lookup by name alone would only ever check <c>folder/</c> and never find it. Rather than
    /// storing the dated path on every entity — a migration, and a value an attacker could try
    /// to tamper with — the reader searches the dated subdirectories for the randomised name.
    /// </para>
    /// <para>
    /// The search is bounded to the folder and its two-level date tree, and every candidate is
    /// re-checked against the root, so the <c>..</c> and absolute-path guards still apply.
    /// </para>
    /// </remarks>
    private string? ResolveSafePath(string folder, string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName)
            || storedFileName.Contains("..", StringComparison.Ordinal)
            || Path.IsPathRooted(storedFileName))
        {
            return null;
        }

        var root = Path.GetFullPath(_options.RootPath);
        var folderRoot = Path.GetFullPath(Path.Combine(root, folder));

        if (!IsInsideRoot(folderRoot, root))
        {
            return null;
        }

        var direct = Path.Combine(folderRoot, storedFileName);

        if (IsInsideRoot(direct, root) && File.Exists(direct))
        {
            return direct;
        }

        // The file was date-partitioned at save time. Search that tree for the name.
        if (!Directory.Exists(folderRoot))
        {
            return null;
        }

        foreach (var year in SafeEnumerate(folderRoot))
        {
            var yearDir = Path.Combine(folderRoot, year);

            if (!IsInsideRoot(yearDir, root) || !Directory.Exists(yearDir))
            {
                continue;
            }

            foreach (var month in SafeEnumerate(yearDir))
            {
                var candidate = Path.Combine(yearDir, month, storedFileName);

                if (IsInsideRoot(candidate, root) && File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Directory names one level down, ignoring anything unreadable.</summary>
    private static string[] SafeEnumerate(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Guards against a resolved path escaping the storage root.
    /// <para>
    /// The separator matters: a bare prefix test accepts <c>C:\storage-evil\x</c> as being
    /// inside <c>C:\storage</c>. Nothing reachable exploits that today — the only
    /// request-derived segment is already rejected for <c>..</c> and rooted paths, and stored
    /// names are server-generated GUIDs — but this is the one guard standing between a future
    /// caller and traversal, so it should not rely on that.
    /// </para>
    /// </summary>
    private static bool IsInsideRoot(string candidate, string root)
    {
        var normalisedRoot = Path.GetFullPath(root)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var normalisedCandidate = Path.GetFullPath(candidate);

        return normalisedCandidate.Equals(normalisedRoot, StringComparison.OrdinalIgnoreCase)
            || normalisedCandidate.StartsWith(
                normalisedRoot + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }

    private static string GetContentType(string extension) => extension switch
    {
        ".pdf" => "application/pdf",
        ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".ppt" => "application/vnd.ms-powerpoint",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".xls" => "application/vnd.ms-excel",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".txt" => "text/plain",
        ".zip" => "application/zip",
        _ => "application/octet-stream"
    };
}

/// <summary>Raised when an upload has a disallowed extension.</summary>
public sealed class InvalidFileExtensionException : Exception
{
    public InvalidFileExtensionException(string extension)
        : base($"File extension '{extension}' is not allowed.")
        => Extension = extension;

    public string Extension { get; }
}