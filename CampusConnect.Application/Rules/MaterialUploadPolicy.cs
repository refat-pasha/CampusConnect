namespace CampusConnect.Application.Rules;

using CampusConnect.Domain.Common;

/// <summary>Rule identifiers for study materials.</summary>
public static class MaterialRuleCodes
{
    public const string ExtensionNotAllowed = "extension_not_allowed";
    public const string FileTooLarge = "file_too_large";
    public const string FileEmpty = "file_empty";
    public const string SignatureMismatch = "signature_mismatch";
}

/// <summary>What the uploader claims the file is, plus what its bytes actually say.</summary>
public sealed record MaterialUploadFacts(
    string OriginalFileName,
    string DeclaredContentType,
    long SizeInBytes,
    IReadOnlyList<byte> HeaderBytes);

/// <summary>Whether a set of bytes is consistent with a claimed file extension.</summary>
public sealed record UploadValidation(
    bool IsValid,
    string NormalisedExtension,
    string ResolvedContentType,
    IReadOnlyList<Error> Violations);

/// <summary>
/// Extension, size and content-signature validation for an upload. Pure and static like every
/// other engine here: the header bytes arrive as a value so the checks are unit-testable.
/// </summary>
/// <remarks>
/// The signature check is the one that matters. An extension and a browser-supplied content
/// type are both attacker-controlled, so an executable renamed to <c>.pdf</c> sails through
/// both. Every format with a recognisable header has a magic-number list below; a format
/// without one is accepted on its extension alone, which is stated honestly rather than
/// pretending to a check that is not there.
/// </remarks>
public static class MaterialUploadPolicy
{
    /// <summary>Magic numbers for formats we accept, keyed by extension.</summary>
    private static readonly Dictionary<string, byte[][]> Signatures =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = [[0x25, 0x50, 0x44, 0x46]],
            [".png"] = [[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]],
            [".gif"] = [[0x47, 0x49, 0x46, 0x38]],
            [".jpg"] = [[0xFF, 0xD8, 0xFF]],
            [".jpeg"] = [[0xFF, 0xD8, 0xFF]],
            [".zip"] = [[0x50, 0x4B, 0x03, 0x04], [0x50, 0x4B, 0x05, 0x06], [0x50, 0x4B, 0x07, 0x08]],

            // Office formats are ZIP containers, so they share the PK header.
            [".docx"] = [[0x50, 0x4B, 0x03, 0x04]],
            [".xlsx"] = [[0x50, 0x4B, 0x03, 0x04]],
            [".pptx"] = [[0x50, 0x4B, 0x03, 0x04]],

            // Legacy binary Office formats use the OLE compound-file header.
            [".doc"] = [[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]],
            [".xls"] = [[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]],
            [".ppt"] = [[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]]
        };

    /// <summary>Resolves the content type from the extension, never from the client.</summary>
    public static string ContentTypeFor(string extension) => extension.ToLowerInvariant() switch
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

    /// <summary>
    /// True when the file's leading bytes match the extension. Text formats have no magic
    /// number, so the check returns true for them and the extension carries the whole decision.
    /// </summary>
    public static bool SignatureMatches(string extension, IReadOnlyList<byte> header)
    {
        if (!Signatures.TryGetValue(extension, out var candidates))
        {
            return true;
        }

        foreach (var candidate in candidates)
        {
            if (header.Count < candidate.Length)
            {
                continue;
            }

            var matches = true;

            for (var i = 0; i < candidate.Length; i++)
            {
                if (header[i] != candidate[i])
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                return true;
            }
        }

        return false;
    }
    public static UploadValidation Evaluate(
        MaterialUploadFacts facts,
        IReadOnlyCollection<string> allowedExtensions,
        long maxSizeInBytes)
    {
        var violations = new List<Error>();
        var extension = Path.GetExtension(facts.OriginalFileName).ToLowerInvariant();

        if (string.IsNullOrEmpty(extension))
        {
            violations.Add(Error.Validation(
                MaterialRuleCodes.ExtensionNotAllowed,
                "The file has no extension, so its type cannot be determined."));

            return new UploadValidation(false, extension, "application/octet-stream", violations);
        }

        if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            violations.Add(Error.Validation(
                MaterialRuleCodes.ExtensionNotAllowed,
                $"Files of type '{extension}' are not accepted. Allowed: " +
                string.Join(", ", allowedExtensions) + "."));
        }

        if (facts.SizeInBytes <= 0)
        {
            violations.Add(Error.Validation(
                MaterialRuleCodes.FileEmpty, "The file is empty."));
        }
        else if (facts.SizeInBytes > maxSizeInBytes)
        {
            // Rejected with the actual sizes named. "Upload failed" tells a student nothing
            // they can act on.
            violations.Add(Error.Validation(
                MaterialRuleCodes.FileTooLarge,
                $"'{facts.OriginalFileName}' is {facts.SizeInBytes / 1024.0 / 1024.0:0.#} MB, " +
                $"which exceeds the {maxSizeInBytes / 1024 / 1024} MB limit."));
        }

        if (!SignatureMatches(extension, facts.HeaderBytes))
        {
            violations.Add(Error.Validation(
                MaterialRuleCodes.SignatureMismatch,
                $"'{facts.OriginalFileName}' does not look like a {extension} file. " +
                "The extension does not match its contents."));
        }

        return new UploadValidation(
            violations.Count == 0,
            extension,
            ContentTypeFor(extension),
            violations);
    }
}

/// <summary>
/// Resolves the content type used to SERVE a stored file.
/// <para>
/// The stored <c>ContentType</c> column holds whatever the uploading browser claimed, which makes
/// it attacker-controlled. Echoing it into a response header lets a student upload something
/// declaring <c>text/html</c> and have the download action render it as a page in the
/// application's own origin — stored XSS running with the victim's session. Nothing derived from
/// client input may reach a response header.
/// </para>
/// </summary>
public static class StoredFileContentType
{
    /// <summary>
    /// The only types considered safe to render in the app's origin. Everything else is served as
    /// a download so the browser never interprets it.
    /// </summary>
    private static readonly HashSet<string> SafeToRender =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "application/pdf",
            "image/png",
            "image/jpeg",
            "image/gif",
            "text/plain"
        };

    /// <summary>
    /// Resolves the type for a download response. Anything not on the safe list is forced to
    /// <see cref="AlwaysDownload"/>.
    /// </summary>
    public static string ForDownload(string? extension)
    {
        var resolved = MaterialUploadPolicy.ContentTypeFor(
            string.IsNullOrWhiteSpace(extension) ? string.Empty : extension);

        return SafeToRender.Contains(resolved) ? resolved : AlwaysDownload;
    }

    /// <summary>
    /// Forced for files that are always student-supplied. A submission is never rendered; it is
    /// only ever downloaded.
    /// </summary>
    public const string AlwaysDownload = "application/octet-stream";
}
