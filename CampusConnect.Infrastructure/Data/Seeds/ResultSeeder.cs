namespace CampusConnect.Infrastructure.Data.Seeds;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Seeds the grading scale, a scheduled exam and published results so grading, publication
/// and the transcript are all demonstrable on a fresh clone.
/// </summary>
/// <remarks>
/// Idempotent: skipped once any result exists, so real marks are never overwritten.
/// <para>
/// The scale is seeded first and deliberately. Without one, no mark can be graded at all,
/// and every grading screen would be permanently blocked by a missing reference table.
/// </para>
/// <para>
/// Marks are resolved through the real <c>GradeCalculator</c> rather than hardcoded grades, so
/// seeded data can never contradict the rules the application enforces.
/// </para>
/// </remarks>
public sealed class ResultSeeder(AppDbContext db, ILogger<ResultSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedGradeScaleAsync(cancellationToken);

        if (await db.CourseResults.IgnoreQueryFilters().AnyAsync(cancellationToken))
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

        var scale = await db.GradeScales
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IsActive, cancellationToken);

        if (scale is null)
        {
            return;
        }

        var bands = await db.GradeBands
            .AsNoTracking()
            .Where(b => b.GradeScaleId == scale.Id)
            .Select(b => new GradeBandRule(
                b.Letter, b.MinPercentage, b.MaxPercentage, b.GradePoint, b.IsPass))
            .ToListAsync(cancellationToken);

        var results = new List<CourseResult>();
        var exams = new List<Exam>();

        foreach (var offering in offerings)
        {
            var students = await db.CourseRegistrations
                .AsNoTracking()
                .Where(r => r.OfferingId == offering.Id && r.Status == RegistrationStatus.Registered)
                .OrderBy(r => r.StudentId)
                .Select(r => r.StudentId)
                .ToListAsync(cancellationToken);

            foreach (var studentId in students)
            {
                var marks = MarkFor(studentId);
                var percentage = GradeCalculator.Percentage(marks);
                var grade = GradeCalculator.Resolve(percentage, bands);

                if (grade is null)
                {
                    continue;
                }

                results.Add(new CourseResult
                {
                    OfferingId = offering.Id,
                    StudentId = studentId,
                    AttendanceMarks = marks.AttendanceMarks,
                    AssignmentMarks = marks.AssignmentMarks,
                    MidtermMarks = marks.MidtermMarks,
                    FinalMarks = marks.FinalMarks,
                    AttendanceOutOf = marks.AttendanceOutOf,
                    AssignmentOutOf = marks.AssignmentOutOf,
                    MidtermOutOf = marks.MidtermOutOf,
                    FinalOutOf = marks.FinalOutOf,
                    TotalPercentage = percentage,
                    LetterGrade = grade.Letter,
                    GradePoint = grade.GradePoint,
                    GradeScaleId = scale.Id,

                    // Published, because a transcript full of pending rows demonstrates nothing.
                    Status = grade.IsPass ? ResultStatus.Published : ResultStatus.Failed,
                    IsPublished = true,
                    PublishedAt = DateTime.UtcNow
                });
            }

            exams.Add(new Exam
            {
                OfferingId = offering.Id,
                Title = $"{offering.Course.Code} Final Examination",
                ExamType = ExamType.Final,
                StartsAt = DateTime.Now.AddDays(21).Date.AddHours(10),
                EndsAt = DateTime.Now.AddDays(21).Date.AddHours(12),
                RequiresAttendanceEligibility = true,
                Status = ExamStatus.Published
            });
        }

        if (results.Count == 0)
        {
            return;
        }

        db.Exams.AddRange(exams);
        db.CourseResults.AddRange(results);

        await db.SaveChangesAsync(cancellationToken);

        await RefreshStudentCachesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded grading scale '{Scale}', {Exams} exam(s) and {Results} published result(s).",
            scale.Name, exams.Count, results.Count);
    }

/// <summary>
    /// The institution's default 4.0 scale. Upper bounds are exclusive and the top band runs
    /// past 100, so every band is a simple "&gt;= min and &lt; max" comparison and full marks
    /// still land in the top band.
    /// </summary>
    private async Task SeedGradeScaleAsync(CancellationToken cancellationToken)
    {
        if (await db.GradeScales.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var scale = new GradeScale
        {
            Name = "Default 4.0 Scale",
            IsActive = true,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        // The navigation is declared ICollection, so the bands are added one at a time. Assigning
        // a List<T> to it first would work too, but adding individually keeps the intent
        // obvious and avoids depending on the declared collection type.
        scale.Bands.Add(Band(scale, "A+", 80m, 101m, 4.00m, true, 1));
        scale.Bands.Add(Band(scale, "A", 75m, 80m, 3.75m, true, 2));
        scale.Bands.Add(Band(scale, "A-", 70m, 75m, 3.50m, true, 3));
        scale.Bands.Add(Band(scale, "B+", 65m, 70m, 3.25m, true, 4));
        scale.Bands.Add(Band(scale, "B", 60m, 65m, 3.00m, true, 5));
        scale.Bands.Add(Band(scale, "B-", 55m, 60m, 2.75m, true, 6));
        scale.Bands.Add(Band(scale, "C+", 50m, 55m, 2.50m, true, 7));
        scale.Bands.Add(Band(scale, "C", 45m, 50m, 2.00m, true, 8));
        scale.Bands.Add(Band(scale, "D", 40m, 45m, 1.00m, false, 9));
        scale.Bands.Add(Band(scale, "F", 0m, 40m, 0.00m, false, 10));

        db.GradeScales.Add(scale);

        await db.SaveChangesAsync(cancellationToken);
    }

    private static GradeBand Band(
        GradeScale scale,
        string letter,
        decimal min,
        decimal max,
        decimal points,
        bool isPass,
        int order) => new()
        {
            GradeScale = scale,
            Letter = letter,
            MinPercentage = min,
            MaxPercentage = max,
            GradePoint = points,
            IsPass = isPass,
            SortOrder = order
        };

    /// <summary>
    /// Plausible component marks. The spread runs from a strong result down to a genuine
    /// fail, so the pass/fail boundary and the CGPA weighting are both observable.
    /// Derived from the id rather than Random(), so every clone produces identical figures.
    /// </summary>
    /// <remarks>
    /// The spread is computed modulo the component maximum and then clamped. Adding an
    /// unclamped remainder reaches one past the maximum at the top of the range — a midterm of
    /// 21 out of 20 — which the mark-entry policy would then reject on the teacher's very
    /// first save. Seeded data that the application considers invalid is worse than no data.
    /// </remarks>
    private static MarkComponents MarkFor(Guid studentId)
    {
        // Guid.GetHashCode() may be negative, and a negative seed would push marks below zero.
        var seed = Math.Abs(studentId.GetHashCode() % 100);

        return new MarkComponents(
            Within(8m, seed % 3, 10m),
            Within(7m, seed % 4, 10m),
            Within(12m, seed % 9, 20m),
            Within(30m, seed % 30, 60m),
            10m, 10m, 20m, 60m);
    }

    /// <summary>Adds a spread to a base and caps the result at the component maximum.</summary>
    private static decimal Within(decimal baseline, int spread, decimal maximum)
        => Math.Min(baseline + spread, maximum);

    /// <summary>
    /// Brings the cached CGPA and earned credits in line with the seeded results, so the
    /// student dashboard agrees with the transcript from the first run.
    /// </summary>
    private async Task RefreshStudentCachesAsync(CancellationToken cancellationToken)
    {
        var students = await db.Students.ToListAsync(cancellationToken);

        foreach (var student in students)
        {
            var results = await db.CourseResults
                .AsNoTracking()
                .Where(r => r.StudentId == student.Id &&
                            (r.Status == ResultStatus.Published || r.Status == ResultStatus.Failed) &&
                            r.GradePoint != null)
                .Select(r => new { r.GradePoint, Credits = r.Offering.Course.CreditHours, r.Status })
                .ToListAsync(cancellationToken);

            student.CurrentCgpa = GradeCalculator.GradePointAverage(
                results.Select(r => new WeightedGrade(r.Credits, r.GradePoint!.Value)));

            student.CreditsEarned = results
                .Where(r => r.Status == ResultStatus.Published)
                .Sum(r => r.Credits);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
