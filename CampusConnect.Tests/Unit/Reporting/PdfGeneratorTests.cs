namespace CampusConnect.Tests.Unit.Reporting;

using CampusConnect.Application.Services.Reporting;
using CampusConnect.Infrastructure.Services;
using FluentAssertions;
using Xunit;

/// <summary>
/// PDF generation.
/// <para>
/// These actually render a document rather than asserting on types, because every failure mode
/// of a PDF library is deferred to the point of drawing: a missing font, a bad licence setting
/// or an invalid layout all compile cleanly and then throw at runtime, which is exactly when
/// nobody wants to find out.
/// </para>
/// </summary>
public class PdfGeneratorTests
{
    private static PdfDocument Sample() => new(
        Title: "Academic Transcript",
        Subtitle: "Spring 2026",
        Sections:
        [
            new("Student",
            [
                new("Name", "Reza Karim"),
                new("Student number", "S-2026-0042"),
                new("Programme", "BSc Computer Science")
            ]),
            new("Summary",
            [
                new("Courses completed", "38"),
                new("Credits earned", "132"),
                new("CGPA", "3.61")
            ])
        ],
        Notes: ["This transcript is issued without a seal.", "Verify at the registrar's office."]);

    [Fact]
    public void Generate_ShouldReturnAValidPdf()
    {
        var generator = new PdfGenerator();

        var bytes = generator.Generate(Sample());

        bytes.Should().NotBeEmpty();

        // A PDF always opens with the %PDF- magic bytes. Checking them distinguishes "a real
        // document" from "an error message that happened to be written to a byte array".
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
    }

    [Fact]
    public void Generate_ShouldProduceAPdfEndingWithAnEofMarker()
    {
        var generator = new PdfGenerator();

        var bytes = generator.Generate(Sample());

        // Trailing %%EOF. A truncated file still starts with %PDF- and opens in some readers
        // with the last page missing.
        var tail = System.Text.Encoding.ASCII
            .GetString(bytes, Math.Max(0, bytes.Length - 32), Math.Min(32, bytes.Length));

        tail.Should().Contain("%%EOF");
    }

    [Fact]
    public void Generate_WithNoSections_ShouldStillProduceADocument()
    {
        // An empty document must not throw. A student with no results should receive a
        // transcript that says so, not an error page.
        var generator = new PdfGenerator();

        var document = new PdfDocument("Transcript", "Spring 2026", []);

        var bytes = generator.Generate(document);

        bytes.Should().NotBeEmpty();
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
    }

    [Fact]
    public void Generate_WithANullDocument_ShouldBeRejected()
    {
        var generator = new PdfGenerator();

        var act = () => generator.Generate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Generate_WithALargeDocument_ShouldStayUnderThe10mbPdfLimit()
    {
        // Viewers refuse documents past roughly 10 MB. A registrar asking for several years of
        // one student's record must get a file, not a silent truncation.
        var generator = new PdfGenerator();

        var fields = Enumerable.Range(1, 400)
            .Select(i => new PdfField($"Course {i}", "CS-000 — 3 credits — grade A"))
            .ToList();

        var document = new PdfDocument("Transcript", "Full history", [new("Courses", fields)]);

        var bytes = generator.Generate(document);

        bytes.Length.Should().BeLessThan(10 * 1024 * 1024);
    }

    [Fact]
    public void Generate_CalledTwice_ShouldBeStable()
    {
        // QuestPDF caches font and licence state in static configuration. If that were
        // reconfigured per call the second render could differ or throw, so the same input is
        // rendered twice to prove the static setup is actually safe.
        var generator = new PdfGenerator();

        var first = generator.Generate(Sample());
        var second = generator.Generate(Sample());

        second.Should().HaveCount(first.Length);
    }
}
