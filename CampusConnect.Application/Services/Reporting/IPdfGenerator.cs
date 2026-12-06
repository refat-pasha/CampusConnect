namespace CampusConnect.Application.Services.Reporting;

/// <summary>A block of a generated PDF: a heading plus rows of label/value pairs.</summary>
public sealed record PdfSection(string Heading, IReadOnlyList<PdfField> Fields);

public sealed record PdfField(string Label, string Value);

/// <summary>Everything needed to lay out one student-facing document.</summary>
public sealed record PdfDocument(
    string Title,
    string Subtitle,
    IReadOnlyList<PdfSection> Sections,
    IReadOnlyList<string>? Notes = null);

public interface IPdfGenerator
{
    /// <summary>Renders a document to PDF bytes.</summary>
    byte[] Generate(PdfDocument document);
}