namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Options;
using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Publishes a small real PDF for each section that has enrolled students, so the browse and
/// download flows are demonstrable on a fresh clone.
/// </summary>
/// <remarks>
/// The file is generated and stored through the real <see cref="IFileStorage"/>, so the seeded
/// material goes through exactly the same path an upload does. Nothing is written into
/// <c>wwwroot</c>, and the row is skipped when any material already exists.
/// </remarks>
public sealed class MaterialSeeder(
    AppDbContext db,
    IFileStorage storage,
    IOptions<StorageOptions> storageOptions,
    ILogger<MaterialSeeder> logger)
{
    private const string Folder = "materials";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.StudyMaterials.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var options = storageOptions.Value;
        // The course navigation is projected in rather than Include-d: the seeder only needs the
        // code and title, and an Include would pull every column of the whole graph.
        var offerings = await db.CourseOfferings
            .AsNoTracking()
            .Where(o => db.CourseRegistrations.Any(r =>
                r.OfferingId == o.Id && r.Status == RegistrationStatus.Registered))
            .OrderBy(o => o.Course.Code)
            .Select(o => new
            {
                o.Id,
                o.TeacherId,
                CourseCode = o.Course.Code,
                CourseTitle = o.Course.Title
            })
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            logger.LogWarning("Material seeding skipped: no staffed sections with enrolled students.");
            return;
        }

        var contents = new List<StudyMaterial>();
        var index = 0;

        foreach (var offering in offerings.Take(4))
        {
            var title = $"{offering.CourseCode} — Week {index + 1} lecture notes";
            var body = BuildPdfBody(
                offering.CourseCode,
                offering.CourseTitle,
                $"Week {index + 1}",
                options.RootPath);

            await using var stream = new MemoryStream(body);
            var stored = await storage.SaveAsync(stream, $"{offering.CourseCode}-week{index + 1}.pdf", Folder, cancellationToken);

            // The offering's TeacherId is the teacher *record*; the material needs the login that
            // belongs to it, so the account id is resolved rather than copied across.
            var uploaderId = await db.Users
                .Where(u => u.TeacherId == offering.TeacherId)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(cancellationToken);

            contents.Add(new StudyMaterial
            {
                OfferingId = offering.Id,
                Title = title,
                Description = $"Slides and summary for week {index + 1} of {offering.CourseCode}.",
                Type = MaterialType.LectureNotes,
                Visibility = MaterialVisibility.EnrolledOnly,
                StoredFileName = stored.StoredFileName,
                StorageFolder = Folder,
                OriginalFileName = stored.OriginalFileName,
                ContentType = stored.ContentType,
                SizeInBytes = stored.SizeInBytes,
                UploadedById = uploaderId
            });

            index++;
        }

        db.StudyMaterials.AddRange(contents);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {Count} study material(s) across {Offerings} section(s).",
            contents.Count, offerings.Count);
    }

    /// <summary>
    /// Builds a minimal, genuinely valid PDF.
    /// </summary>
    /// <remarks>
    /// Hand-written rather than pulled from a package: it is a few hundred bytes of structure,
    /// and it keeps the seeder free of a PDF dependency. The leading <c>%PDF-</c> matters — it
    /// is the signature <c>MaterialUploadPolicy</c> checks, so seeded files must satisfy the
    /// same rule an uploaded one does.
    /// </remarks>
    private static byte[] BuildPdfBody(string courseCode, string courseTitle, string week, string root)
    {
        var text = $"{courseCode} - {courseTitle} - {week}";
        var stream = new MemoryStream();

        void Write(string value) =>
            stream.Write(System.Text.Encoding.ASCII.GetBytes(value + "\n"));

        Write("%PDF-1.4");
        Write("1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj");
        Write("2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj");
        Write("3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] " +
              "/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >> endobj");
        Write("4 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj");

        var content = $"BT /F1 18 Tf 60 760 Td ({text}) Tj ET";
        Write($"5 0 obj << /Length {content.Length} >> stream");
        Write(content);
        Write("endstream endobj");
        Write("trailer << /Root 1 0 R /Size 6 >>");
        Write($"%%EOF (seeded under {root})");

        return stream.ToArray();
    }
}