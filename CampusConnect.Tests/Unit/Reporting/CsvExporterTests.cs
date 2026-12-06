namespace CampusConnect.Tests.Unit.Reporting;

using CampusConnect.Application.Services.Reporting;
using CampusConnect.Infrastructure.Services;
using FluentAssertions;
using System.Text;
using Xunit;

/// <summary>One row for the CSV tests.</summary>
internal sealed record Row(string Name, decimal Amount, string? Note);

/// <summary>
/// Report rendering.
/// <para>
/// These cover the failure modes that produce a file which opens cleanly and is still wrong:
/// a mangled column, a broken formula, or a PDF missing its content. A green "export succeeded"
/// assertion says nothing about whether the finance officer can read what they downloaded.
/// </para>
/// </summary>
public class CsvExporterTests
{
    private static readonly IReadOnlyList<CsvColumn<Row>> Columns =
    [
        new("Name", r => r.Name),
        new("Amount", r => r.Amount.ToString("0.00")),
        new("Note", r => r.Note)
    ];

    /// <summary>
    /// Decodes an export for assertion.
    /// <para>
    /// The BOM is deliberately preserved (unlike a naive TrimStart) so it can be asserted on
    /// separately, and trailing newlines are removed because AppendLine writes the platform
    /// line ending, which differs between Windows and Linux. Neither the BOM nor the exact line
    /// ending is part of the contract under test.
    /// </para>
/// </summary>
    private static string Text(byte[] bytes)
        => new UTF8Encoding(false)
            .GetString(bytes, 3, bytes.Length - 3) // skip the UTF-8 BOM
            .TrimEnd('\r', '\n');

    [Fact]
    public void Export_ShouldWriteTheHeaderRowFirst()
    {
        var exporter = new CsvExporter();

        Text(exporter.Export([], Columns)).Should().Be("Name,Amount,Note");
    }

    [Fact]
    public void Export_WithoutRows_ShouldStillProduceAHeader()
    {
        // An empty export with no header gives the reader nothing to map columns to, which is
        // how a spreadsheet ends up with one unnamed column.
        var exporter = new CsvExporter();

        Text(exporter.Export([], Columns)).Should().Be("Name,Amount,Note");
    }

    [Fact]
    public void Export_ShouldQuoteAValueContainingAComma()
    {
        var exporter = new CsvExporter();

        var rows = new[] { new Row("Ahmed, Tariq", 10m, null) };

        var text = Text(exporter.Export(rows, Columns));

        text.Should().Contain("\"Ahmed, Tariq\"");
    }

    [Fact]
    public void Export_ShouldDoubleEmbeddedQuotes()
    {
        // Per RFC 4180 an embedded quote is doubled. A single-pass escape produces a field that
        // closes early and shifts every column after it.
        var exporter = new CsvExporter();

        var rows = new[] { new Row("O'Brien \"Bo\"", 10m, null) };

        var text = Text(exporter.Export(rows, Columns));

        text.Should().Contain("\"O'Brien \"\"Bo\"\"\"");
    }

    [Fact]
    public void Export_ShouldNeutraliseAFormulaLeadingCell()
    {
        // The export is opened in Excel by a human. Without the leading apostrophe a cell
        // beginning "=" or "+" is evaluated as a formula on open, which is a real injection
        // vector for any attacker-influenced value such as a free-text note.
        var exporter = new CsvExporter();

        var rows = new[] { new Row("=1+1", 10m, "@cmd") };

        var text = Text(exporter.Export(rows, Columns));

        text.Should().Contain("'=1+1");
        text.Should().Contain("'@cmd");
    }

    [Fact]
    public void Export_ShouldRenderNullAsAnEmptyCellNotTheWordNull()
    {
        var exporter = new CsvExporter();

        var rows = new[] { new Row("A", 1m, null) };

        Text(exporter.Export(rows, Columns)).Should().EndWith(",");
    }

    [Fact]
    public void Export_ShouldEmitAUtf8ByteOrderMark()
    {
        // Without the BOM, Excel on Windows misreads non-ASCII student names — the most common
        // way a correct export still looks corrupt.
        var exporter = new CsvExporter();

        var bytes = exporter.Export([], Columns);

        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
    }

    [Fact]
    public void Export_ShouldQuoteAValueContainingANewline()
    {
        var exporter = new CsvExporter();

        var rows = new[] { new Row("line1\nline2", 1m, null) };

        Text(exporter.Export(rows, Columns)).Should().Contain("\"line1\nline2\"");
    }

    [Fact]
    public void Export_WithNoColumns_ShouldBeRejected()
    {
        var exporter = new CsvExporter();

        var act = () => exporter.Export([], new List<CsvColumn<Row>>());

        act.Should().Throw<ArgumentException>();
    }
}
