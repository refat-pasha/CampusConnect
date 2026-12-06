namespace CampusConnect.Infrastructure.Services;

using CampusConnect.Application.Services.Reporting;
using CampusConnect.Domain.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

/// <summary>
/// Renders student-facing documents (transcripts, fee receipts) as PDF using QuestPDF.
/// <para>
/// Static configuration is set once in the static constructor rather than per call, because
/// QuestPDF caches font and licence state and reconfiguring it on every export is a measurable
/// cost on a report that generates hundreds of pages.
/// </para>
/// <para>
/// Under the QuestPDF Community licence. That licence is free for individuals and organisations
/// below USD 1M annual revenue; a commercial deployment of this project must purchase one.
/// </para>
/// </summary>
public sealed class PdfGenerator : IPdfGenerator
{
    private static readonly byte[] Accent = [0x2F, 0x5B, 0xEA];
    private static readonly byte[] Ink = [0x1B, 0x21, 0x37];
    private static readonly byte[] Muted = [0x6B, 0x74, 0x88];
    private static readonly byte[] Rule = [0xE3, 0xE7, 0xF0];

    static PdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // The bundled Lato font is used deliberately rather than a system font. QuestPDF's own
        // guidance is to deploy the font with the application: fonts installed on the host differ
        // between machines, and a slim container may have none at all — so a PDF that renders on
        // a developer laptop can silently lose its text in production. Lato also covers Latin,
        // Greek and Cyrillic, which is more than the ASCII this system produces.
        QuestPDF.Settings.UseSystemFonts = false;
    }

    public byte[] Generate(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.8f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor(ToHex(Ink)));

                page.Header().Element(c => ComposeHeader(c, document));
                page.Content().Element(c => ComposeBody(c, document));
                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, PdfDocument model)
    {
        container
            .Column(column =>
            {
                column.Item().Text("CampusConnect")
                    .FontSize(9).SemiBold().FontColor(ToHex(Accent)).LetterSpacing(0.06f);

                column.Item().PaddingTop(6).Text(model.Title)
                    .FontSize(19).SemiBold().FontColor(ToHex(Ink));

                if (!string.IsNullOrWhiteSpace(model.Subtitle))
                {
                    column.Item().PaddingTop(2).Text(model.Subtitle)
                        .FontSize(10).FontColor(ToHex(Muted));
                }

                column.Item().PaddingTop(10).LineHorizontal(1).LineColor(ToHex(Rule));
            });
    }

    private void ComposeBody(IContainer container, PdfDocument model)
    {
        container.PaddingTop(14).Column(column =>
        {
            column.Spacing(18);

            foreach (var section in model.Sections)
            {
                column.Item().Element(c => ComposeSection(c, section));
            }

            if (model.Notes is { Count: > 0 })
            {
                column.Item().PaddingTop(8).Column(notes =>
                {
                    notes.Item().Text("Notes").SemiBold().FontSize(10).FontColor(ToHex(Ink));

                    foreach (var note in model.Notes)
                    {
                        // Bulleted rather than run together, so two notes cannot be misread as one.
                        notes.Item().PaddingTop(4).Text($"•  {note}")
                            .FontSize(9).FontColor(ToHex(Muted));
                    }
                });
            }
        });
    }

    private static void ComposeSection(IContainer container, PdfSection section)
    {
        container.Column(column =>
        {
            column.Item().PaddingBottom(6).Text(section.Heading)
                .SemiBold().FontSize(11).FontColor(ToHex(Ink));

            // A two-column table rather than a flow of paragraphs: a label/value list has to
            // line up, and free-flowing text puts every value at a ragged left edge.
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(170);
                    columns.RelativeColumn();
                });

                foreach (var field in section.Fields)
                {
                    table.Cell().PaddingBottom(4)
                        .Text(field.Label).FontSize(9.5f).FontColor(ToHex(Muted));

                    table.Cell().PaddingBottom(4)
                        .Text(field.Value).FontSize(9.5f).SemiBold().FontColor(ToHex(Ink));
                }
            });
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container
            .BorderTop(1).BorderColor(ToHex(Rule))
            .PaddingTop(6)
            .Row(row =>
            {
                row.RelativeItem().Text("Generated by CampusConnect")
                    .FontSize(8).FontColor(ToHex(Muted));

                // Page numbers of total: a detached page from a transcript is ambiguous.
                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(t => t.FontSize(8).FontColor(ToHex(Muted)));
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
    }

    private static string ToHex(byte[] rgb) => $"#{rgb[0]:X2}{rgb[1]:X2}{rgb[2]:X2}";
}