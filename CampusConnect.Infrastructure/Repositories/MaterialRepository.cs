namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Materials;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

/// <summary>Study material queries, with the access rules resolved in SQL.</summary>
public sealed class MaterialRepository(AppDbContext db) : IMaterialRepository
{
    public async Task<IReadOnlyList<MaterialOfferingPick>> GetVisibleOfferingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // A teacher sees the sections they teach; a student sees sections they are registered
        // for. Both are resolved through the identity tables, because a login id is not the
        // same row as the teacher or student academic record it links to.
        //
        // The teacher test must join through ApplicationUser.TeacherId: CourseOffering.TeacherId
        // is the Teacher entity id, and comparing it to the ApplicationUser id directly never
        // matches — which silently gave every teacher an empty section list and an upload form
        // saying "No sections".
        var teacherOfferings = await db.CourseOfferings
            .AsNoTracking()
            .Where(o => db.Users.Any(u => u.Id == userId && u.TeacherId == o.TeacherId))
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        var studentOfferings = await (
            from reg in db.CourseRegistrations.AsNoTracking()
            join user in db.Users.AsNoTracking() on reg.StudentId equals user.StudentId
            join offering in db.CourseOfferings.AsNoTracking() on reg.OfferingId equals offering.Id
            where user.Id == userId && reg.Status == RegistrationStatus.Registered
            select offering.Id)
            .Distinct()
            .ToListAsync(cancellationToken);

        var ids = teacherOfferings.Concat(studentOfferings).Distinct().ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .OrderBy(o => o.Course.Code)
            .ThenBy(o => o.SectionCode)
            .Select(o => new MaterialOfferingPick(
                o.Id,
                o.Course.Code,
                o.Course.Title,
                o.SectionCode,
                db.StudyMaterials.Count(m =>
                    m.OfferingId == o.Id && m.Status == MaterialStatus.Published)))
            .ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<MaterialDto>> GetMaterialsAsync(
        Guid offeringId,
        Guid userId,
        IReadOnlyCollection<string> roles,
        string? search,
        MaterialType? type,
        CancellationToken cancellationToken = default)
    {
        var query = db.StudyMaterials
            .AsNoTracking()
            .Where(m => m.OfferingId == offeringId && m.Status == MaterialStatus.Published);

        query = ApplyVisibility(query, userId, roles);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Title and description only. The stored file name is deliberately not searched:
            // it is an internal detail, and matching on it would leak its shape to a prober.
            var term = search.Trim();

            query = query.Where(m =>
                m.Title.Contains(term) ||
                (m.Description != null && m.Description.Contains(term)));
        }

        if (type is { } filter)
        {
            query = query.Where(m => m.Type == filter);
        }

        return await query
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new MaterialDto
            {
                Id = m.Id,
                OfferingId = m.OfferingId,
                CourseCode = m.Offering.Course.Code,
                CourseTitle = m.Offering.Course.Title,
                SectionCode = m.Offering.SectionCode,
                Title = m.Title,
                Description = m.Description,
                Type = m.Type,
                Visibility = m.Visibility,
                Status = m.Status,

                // The stored name is deliberately absent from this projection.
                FileName = m.OriginalFileName,
                ContentType = m.ContentType,
                SizeInBytes = m.SizeInBytes,
                DownloadCount = m.DownloadCount,
                UploadedAt = m.CreatedAt,
                CanManage = db.Users.Any(u => u.Id == userId && u.TeacherId == m.Offering.TeacherId)
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Narrows a material query to what this viewer is entitled to see.
    /// </summary>
    /// <remarks>
    /// Resolved in SQL rather than by filtering a list in memory, so a restricted material is
    /// never even loaded into the process. <c>EnrolledOnly</c> tests the offering's teacher
    /// and the course roll, so a student who has dropped the course stops seeing its material.
    /// </remarks>
    /// <remarks>
    /// An instance method rather than static: the enrolled-student test has to reach the
    /// context, and a primary-constructor parameter cannot be captured in a lambda or a
    /// static member.
    /// </remarks>
    // MaterialVisibility.EnrolledOnly and the Teachers audience are resolved against the viewer's
    // linked records, not their login id. CourseOffering.TeacherId is the *Teacher entity* id while
    // userId is the *ApplicationUser* id, so comparing the two directly never matches and every
    // teacher is silently denied their own course material.
    //
    // The two ownership tests are written inline rather than extracted into Teaches()/IsEnrolled()
    // helpers. EF Core translates the expression tree it is given, not the method bodies inside it:
    // a helper call here throws "could not be translated" and returns a 500. The duplication is the
    // price of that constraint, and it is commented so the next reader does not "fix" it back.
    private IQueryable<StudyMaterial> ApplyVisibility(
        IQueryable<StudyMaterial> query,
        Guid userId,
        IReadOnlyCollection<string> roles)
        => query.Where(m =>
            m.Visibility == MaterialVisibility.Everyone ||
            (m.Visibility == MaterialVisibility.Students &&
             (roles.Contains(AppRoles.Student) || roles.Contains(AppRoles.SuperAdmin))) ||
            (m.Visibility == MaterialVisibility.Teachers &&
             (roles.Contains(AppRoles.Teacher) || roles.Contains(AppRoles.SuperAdmin))) ||
            (m.Visibility == MaterialVisibility.EnrolledOnly &&
             (db.Users.Any(u => u.Id == userId && u.TeacherId == m.Offering.TeacherId) ||
              db.CourseRegistrations.Any(r =>
                  r.OfferingId == m.OfferingId &&
                  r.Status == RegistrationStatus.Registered &&
                  db.Users.Any(u => u.Id == userId && u.StudentId == r.StudentId)))));
    public async Task<MaterialFileRecord?> GetFileAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        return await db.StudyMaterials
            .AsNoTracking()
            .Where(m => m.Id == materialId && m.Status == MaterialStatus.Published)
            .Select(m => new MaterialFileRecord(
                m.Id, m.StoredFileName, m.StorageFolder, m.OriginalFileName,
                m.ContentType, m.SizeInBytes))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> CanAccessAsync(
        Guid materialId,
        Guid userId,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
        => await ApplyVisibility(
                db.StudyMaterials.Where(
                    m => m.Id == materialId && m.Status == MaterialStatus.Published),
                userId,
                roles)
            .AnyAsync(cancellationToken);

    public async Task<bool> IsOwnerAsync(
        Guid materialId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => await db.StudyMaterials.AnyAsync(
            m => m.Id == materialId && db.Users.Any(u => u.Id == userId && u.TeacherId == m.Offering.TeacherId), cancellationToken);

    public async Task<Guid> AddAsync(
        MaterialWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var material = new StudyMaterial
        {
            OfferingId = model.OfferingId,
            Title = model.Title,
            Description = model.Description,
            Type = model.Type,
            Visibility = model.Visibility,
            StoredFileName = model.StoredFileName,
            StorageFolder = model.StorageFolder,
            OriginalFileName = model.OriginalFileName,
            ContentType = model.ContentType,
            SizeInBytes = model.SizeInBytes,
            UploadedById = model.UploadedById
        };

        db.StudyMaterials.Add(material);
        await db.SaveChangesAsync(cancellationToken);

        return material.Id;
    }

    public async Task<MaterialFileRecord?> ArchiveAsync(
        Guid materialId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var material = await db.StudyMaterials.FirstOrDefaultAsync(
            m => m.Id == materialId && db.Users.Any(u => u.Id == userId && u.TeacherId == m.Offering.TeacherId), cancellationToken);

        if (material is null)
        {
            return null;
        }

        var record = new MaterialFileRecord(
            material.Id, material.StoredFileName, material.StorageFolder,
            material.OriginalFileName, material.ContentType, material.SizeInBytes);

        material.Status = MaterialStatus.Archived;
        await db.SaveChangesAsync(cancellationToken);

        return record;
    }

    public async Task RecordDownloadAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
        // A counter must never be able to fail a download: it is a popularity signal, not
        // anything the student depends on.
        => await db.StudyMaterials
            .Where(m => m.Id == materialId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.DownloadCount, m => m.DownloadCount + 1),
                cancellationToken);
}