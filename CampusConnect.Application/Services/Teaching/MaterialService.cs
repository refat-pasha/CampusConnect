namespace CampusConnect.Application.Services.Teaching;

using CampusConnect.Application.DTOs.Materials;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Options;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public interface IMaterialService
{
    /// <summary>The browse screen for one offering, with search and type filter.</summary>
    Task<MaterialBrowsePageDto> GetBrowsePageAsync(
        Guid? offeringId,
        string? search,
        MaterialType? type,
        CancellationToken cancellationToken = default);

    /// <summary>Validates and stores an uploaded file, then records the material.</summary>
    Task<Result<Guid>> UploadAsync(
        MaterialUploadFormDto form,
        MaterialUploadFile file,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves a material for download after checking the viewer's access.</summary>
    Task<Result<MaterialDownload>> GetForDownloadAsync(
        Guid materialId,
        CancellationToken cancellationToken = default);

    /// <summary>Archives a material and deletes its file.</summary>
    Task<Result> ArchiveAsync(Guid materialId, CancellationToken cancellationToken = default);
}

/// <summary>Everything the download action needs, already authorised.</summary>
public sealed record MaterialDownload(Stream Content, string FileName, string ContentType);

/// <summary>
/// Study material: validation, storage and access. Like every other service here it holds no
/// rules of its own — <see cref="MaterialUploadPolicy"/> decides what an acceptable file is.
/// </summary>
public sealed class MaterialService(
    IMaterialRepository repository,
    IFileStorage storage,
    ICurrentUser currentUser,
    IOptions<StorageOptions> storageOptions,
    ILogger<MaterialService> logger) : IMaterialService
{
    private const string StorageFolder = "materials";
    private readonly StorageOptions _storage = storageOptions.Value;

    public async Task<MaterialBrowsePageDto> GetBrowsePageAsync(
        Guid? offeringId,
        string? search,
        MaterialType? type,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.GetRequiredUserId();
        var offerings = await repository.GetVisibleOfferingsAsync(userId, cancellationToken);

        var selected = offeringId is { } id && offerings.Any(o => o.Id == id)
            ? id
            : offerings.FirstOrDefault()?.Id;

        var materials = selected is { } chosen
            ? await repository.GetMaterialsAsync(
                chosen, userId, currentUser.Roles, search, type, cancellationToken)
            : [];

        return new MaterialBrowsePageDto
        {
            Offerings = offerings,
            Materials = materials,
            SelectedOfferingId = selected,
            SearchTerm = search,
            TypeFilter = type
        };
    }
    public async Task<Result<Guid>> UploadAsync(
        MaterialUploadFormDto form,
        MaterialUploadFile file,
        CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
        {
            return Result<Guid>.Fail(Error.Validation(
                MaterialRuleCodes.FileEmpty, "Choose a file to upload."));
        }

        var userId = currentUser.GetRequiredUserId();

        // A teacher may only upload to a section they teach. Without this check any teacher
        // could attach material to someone else's course.
        var offerings = await repository.GetVisibleOfferingsAsync(userId, cancellationToken);

        if (!offerings.Any(o => o.Id == form.OfferingId))
        {
            return Result<Guid>.Fail(Error.Forbidden(
                "not_offering_teacher", "You do not teach that course section."));
        }

        // The header is read for the signature check and the stream rewound, because the
        // storage write needs the whole file from the beginning.
        var buffer = new byte[16];
        var read = await file.Content.ReadAtLeastAsync(
            buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);

        var header = buffer[..read];

        if (file.Content.CanSeek)
        {
            file.Content.Seek(0, SeekOrigin.Begin);
        }

        var decision = MaterialUploadPolicy.Evaluate(
            new MaterialUploadFacts(file.FileName, file.ContentType, file.Length, header),
            _storage.AllowedExtensions,
            _storage.MaxFileSizeInBytes);

        if (!decision.IsValid)
        {
            return Result<Guid>.Fail(decision.Violations[0]);
        }

        var stored = await storage.SaveAsync(
            file.Content, file.FileName, StorageFolder, cancellationToken);

        var materialId = await repository.AddAsync(
            new MaterialWriteModel
            {
                OfferingId = form.OfferingId,
                Title = form.Title.Trim(),
                Description = form.Description?.Trim(),
                Type = form.Type,
                Visibility = form.Visibility,
                StoredFileName = stored.StoredFileName,
                StorageFolder = StorageFolder,
                OriginalFileName = stored.OriginalFileName,
                ContentType = stored.ContentType,
                SizeInBytes = stored.SizeInBytes,
                UploadedById = userId
            },
            cancellationToken);

        logger.LogInformation(
            "Material {MaterialId} uploaded by {UserId} ({Bytes} bytes, {ContentType}).",
            materialId, userId, stored.SizeInBytes, stored.ContentType);

        return Result<Guid>.Success(materialId);
    }

    public async Task<Result<MaterialDownload>> GetForDownloadAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.GetRequiredUserId();

        var allowed = await repository.CanAccessAsync(
            materialId, userId, currentUser.Roles, cancellationToken);

        if (!allowed)
        {
            // One message whether the file does not exist or the caller may not have it.
            // Distinguishing them would confirm to a prober that a material exists.
            return Result<MaterialDownload>.Fail(Error.NotFound(
                "material_not_found", "That material was not found, or is not available to you."));
        }

        var record = await repository.GetFileAsync(materialId, cancellationToken);

        if (record is null)
        {
            return Result<MaterialDownload>.Fail(
                Error.NotFound("material_not_found", "That material was not found."));
        }

        var stream = await storage.OpenReadAsync(
            record.StoredFileName, record.StorageFolder, cancellationToken);

        if (stream is null)
        {
            // The row exists but the file is gone: a removed volume, or a failed write.
            logger.LogError("Material {MaterialId} has no file at {StoredFileName}.",
                materialId, record.StoredFileName);

            return Result<MaterialDownload>.Fail(Error.NotFound(
                "material_file_missing",
                "That file is no longer available. Please contact your teacher."));
        }

        await repository.RecordDownloadAsync(materialId, cancellationToken);

        return Result<MaterialDownload>.Success(new MaterialDownload(
            stream, record.OriginalFileName, SafeContentTypeFor(record)));
    }

    public async Task<Result> ArchiveAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.GetRequiredUserId();

        if (!await repository.IsOwnerAsync(materialId, userId, cancellationToken))
        {
            return Result.Failure(
                "not_material_owner", "Only the teacher who uploaded this may withdraw it.");
        }

        var record = await repository.ArchiveAsync(materialId, userId, cancellationToken);

        if (record is not null)
        {
            // The row is archived first, so a storage failure leaves a hidden record rather
            // than a visible material with no file behind it.
            await storage.DeleteAsync(record.StoredFileName, record.StorageFolder, cancellationToken);
        }

        return Result.Success();
    }

    /// <summary>
    /// Resolves the content type used to serve a material.
    /// <para>
    /// The stored value is derived server-side at upload, so it should always be safe — but a row
    /// written before that rule existed, or by a direct database edit, would otherwise be echoed
    /// into a response header and could be rendered as HTML in the application's origin. The
    /// extension is re-derived here so a bad stored value can never reach a browser.
    /// </para>
    /// </summary>
    private static string SafeContentTypeFor(Interfaces.Repositories.MaterialFileRecord record)
    {
        var extension = Path.GetExtension(record.OriginalFileName ?? string.Empty);

        return StoredFileContentType.ForDownload(extension);
    }
}
