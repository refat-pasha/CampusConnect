namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds assignments and a sample submission per registered student so the teacher grading
/// screen and the student assignment list are meaningful on a fresh clone.
/// </summary>
/// <remarks>
/// Idempotent, and skipped once any assignment exists so a teacher's real work is never
/// overwritten on restart. Deadlines are relative to today: one already closed (to exercise
/// the late path) and one still open (so the upload control is usable).
/// <para>
/// Submission rows reference placeholder file names that do not exist on disk. Nothing
/// attempts to open them: the demo data is for the list, status and marks screens, and
/// pretending a real file exists would produce a download that 404s at the worst moment.
/// </para>
/// </remarks>
public sealed class AssignmentSeeder(AppDbContext db, ILogger<AssignmentSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Assignments.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var offerings = await db.CourseOfferings
            .AsNoTracking()
            .Include(o => o.Course)
            .Where(o => db.CourseRegistrations.Any(r =>
                r.OfferingId == o.Id && r.Status == RegistrationStatus.Registered))
            .OrderBy(o => o.Course.Code)
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return;
        }

        var now = DateTime.Now;
        var assignments = new List<Assignment>();
        var submissions = new List<AssignmentSubmission>();

        foreach (var offering in offerings)
        {
            var students = await db.CourseRegistrations
                .AsNoTracking()
                .Where(r => r.OfferingId == offering.Id &&
                            r.Status == RegistrationStatus.Registered)
                .OrderBy(r => r.StudentId)
                .Select(r => r.StudentId)
                .ToListAsync(cancellationToken);

            if (students.Count == 0)
            {
                continue;
            }

            // One closed assignment and one still open, so both the late-submitted and the
            // pending states are visible without editing anything.
            assignments.Add(NewAssignment(
                offering.Id,
                $"{offering.Course.Code} — Problem Set 1",
                "Complete the exercises from chapters 1–3. Show all working.",
                now.AddDays(-7),
                maxMarks: 10m,
                allowsLate: true));

            assignments.Add(NewAssignment(
                offering.Id,
                $"{offering.Course.Code} — Lab Report",
                "Submit your lab report as a single PDF.",
                now.AddDays(14),
                maxMarks: 20m,
                allowsLate: false));

            // The first assignment has already closed, so the first student is recorded as
            // having handed it in late and every other student as on time.
            var closed = assignments[^2];

            foreach (var studentId in students)
            {
                submissions.Add(NewSubmission(closed.Id, studentId, "lab-report.pdf", now.AddDays(-9)));

                if (studentId == students[0])
                {
                    submissions[submissions.Count - 1].Status = SubmissionStatus.Late;
                }
                else
                {
                    submissions[submissions.Count - 1].Status = SubmissionStatus.Submitted;
                }
            }
        }

        if (assignments.Count == 0)
        {
            return;
        }

        db.Assignments.AddRange(assignments);
        db.AssignmentSubmissions.AddRange(submissions);

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {Assignments} assignment(s) with {Submissions} submission(s).",
            assignments.Count, submissions.Count);
    }

    private static Assignment NewAssignment(
        Guid offeringId,
        string title,
        string description,
        DateTime dueAt,
        decimal maxMarks,
        bool allowsLate) => new()
        {
            OfferingId = offeringId,
            Title = title,
            Description = description,
            DueAt = dueAt,
            MaxMarks = maxMarks,
            AllowsLateSubmission = allowsLate,
            IsGraded = true,
            IsPublished = true,
            PublishedAt = dueAt.AddDays(-21)
        };

    private static AssignmentSubmission NewSubmission(
        Guid assignmentId,
        Guid studentId,
        string fileName,
        DateTime submittedAt) => new()
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            StoredFileName = $"seed-{fileName}",
            OriginalFileName = fileName,
            ContentType = "application/pdf",
            SizeInBytes = 48_000,
            SubmittedAt = submittedAt,
            Status = SubmissionStatus.Submitted
        };
}