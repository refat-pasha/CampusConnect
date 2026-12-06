using CampusConnect.Application.DTOs.Fees;
using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Services.Exams;
using CampusConnect.Application.Services.Fees;

namespace CampusConnect.Application.Services.Reporting;

/// <summary>A rendered document, ready to be streamed to the browser.</summary>
public sealed record ReportFile(string FileName, string ContentType, byte[] Content);

/// <summary>
/// Turns the transcript and fee-statement view models into downloadable documents.
/// <para>
/// This is the caller <see cref="IPdfGenerator"/> never had. The generator was written and
/// unit-tested in an earlier phase but no screen invoked it, so the transcript and fee
/// statement were web-only and the "PDF export" feature did not exist for a user.
/// </para>
/// <para>
/// Ownership is decided here, not by the controller: the caller passes the id the signed-in
/// principal resolved, and a student's own id is the only one the student-facing actions can
/// supply. Nothing in this class accepts a client-chosen student id.
/// </para>
/// </summary>
public interface IReportService
{
    /// <summary>Renders a student's transcript as a PDF.</summary>
    Task<ReportFile?> TranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Renders a student's fee statement as a PDF.</summary>
    Task<ReportFile?> FeeStatementAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);
}

public sealed class ReportService(
    IResultService results,
    IFeeService fees,
    IPdfGenerator pdf) : IReportService
{
    public async Task<ReportFile?> TranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var transcript = await results.GetTranscriptAsync(studentId, cancellationToken);

        if (transcript is null)
        {
            return null;
        }

        var summary = new List<PdfField>
        {
            new("Student", transcript.StudentName),
            new("Student number", transcript.StudentNumber),
            new("Program", Blank(transcript.ProgramName)),
            new("Department", Blank(transcript.DepartmentName)),
            new("Cumulative GPA", transcript.CumulativeGpa is { } cgpa ? cgpa.ToString("0.00") : "—"),
            new("Credits attempted", transcript.AttemptedCredits.ToString("0.##")),
            new("Credits earned", transcript.EarnedCredits.ToString("0.##")),
            new("Credits required", transcript.TotalCreditsRequired.ToString("0.##")),
            new("Degree completion", transcript.CompletionPercentage is { } pct
                ? pct.ToString("0.#") + "%"
                : "—")
        };

        var sections = new List<PdfSection>
        {
            new("Summary", summary)
        };

        foreach (var semester in transcript.Semesters)
        {
            var fields = semester.Rows
                .Select(c => new PdfField(
                    $"{c.CourseCode} — {c.CourseTitle}",
                    $"{c.Credits:0.##} cr · {c.LetterGrade ?? "—"} · {c.GradePoint?.ToString("0.00") ?? "—"}"))
                .ToList();

            fields.Add(new PdfField(
                "Semester result",
                $"GPA {semester.SemesterGpa?.ToString("0.00") ?? "—"} · "
                + $"{semester.EarnedCredits:0.##} of {semester.AttemptedCredits:0.##} credits earned"));

            sections.Add(new PdfSection(semester.SemesterName, fields));
        }

        var document = new PdfDocument(
            "Academic transcript",
            transcript.StudentName,
            sections,
            [
                "Only published results appear on this transcript.",
                $"Generated {DateTime.UtcNow:dd MMM yyyy HH:mm} UTC."
            ]);

        return new ReportFile(
            $"transcript-{SafeName(transcript.StudentNumber)}.pdf",
            "application/pdf",
            pdf.Generate(document));
    }

    public async Task<ReportFile?> FeeStatementAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var page = await fees.GetStudentFeePageAsync(studentId, cancellationToken);

        if (page is null)
        {
            return null;
        }

        // Billed comes from the DTO, not from arithmetic on the balance.
        //
        // The page's TotalOwed is the sum of per-sheet balances, each floored at zero, so
        // reconstructing billed as owed + discounted + paid only works while nothing is
        // over-covered. On a 50,000 sheet carrying a 40,000 bursary and 20,000 paid, that
        // reconstruction printed "Total billed 60,000.00" in the summary while the per-sheet
        // section below it printed "Billed 50,000.00" — the statement contradicted itself.
        var summary = new List<PdfField>
        {
            new("Student", page.StudentName),
            new("Student number", page.StudentNumber),
            new("Total billed", page.TotalBilled.ToString("N2")),
            new("Total discounted", page.TotalDiscounted.ToString("N2")),
            new("Total paid", page.TotalPaid.ToString("N2")),
            new("Outstanding", page.TotalOwed.ToString("N2")),
            new("Status", page.HasOverdue ? "Overdue" : "Up to date")
        };

        var sections = new List<PdfSection>
        {
            new("Statement summary", summary)
        };

        foreach (var sheet in page.Sheets)
        {
            sections.Add(new PdfSection(
                $"{sheet.StructureName} ({sheet.AcademicYear}) — {sheet.Status}",
                [
                    new PdfField("Billed", sheet.TotalAmount.ToString("N2")),
                    new PdfField("Discount", sheet.DiscountAmount.ToString("N2")),
                    new PdfField("Paid", sheet.PaidAmount.ToString("N2")),
                    new PdfField("Balance", sheet.BalanceAmount.ToString("N2")),
                    new PdfField("Due date", sheet.DueDate.ToString("dd MMM yyyy"))
                ]));
        }

        var document = new PdfDocument(
            "Fee statement",
            page.StudentName,
            sections,
            [
                "Amounts are in the institution's billing currency.",
                $"Generated {DateTime.UtcNow:dd MMM yyyy HH:mm} UTC."
            ]);

        return new ReportFile(
            $"fee-statement-{SafeName(page.StudentNumber)}.pdf",
            "application/pdf",
            pdf.Generate(document));
    }

    private static string Blank(string value)
        => string.IsNullOrWhiteSpace(value) ? "—" : value;

    /// <summary>
    /// Strips anything that could alter the Content-Disposition filename. The value comes from
    /// the database rather than the request, but a quote or newline in a student number would
    /// still break the header, so it is normalised rather than trusted.
    /// </summary>
    private static string SafeName(string value)
        => new(value.Where(char.IsLetterOrDigit).ToArray());
}
