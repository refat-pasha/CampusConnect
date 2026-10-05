namespace CampusConnect.Application.Services.Reporting;

using System.Globalization;
using System.Text;

/// <summary>Renders rows as RFC 4180 CSV.</summary>
public interface ICsvExporter
{
    /// <summary>
    /// Serialises <paramref name="rows"/> using <paramref name="headers"/> as the first line.
    /// Values are read from each row by the names given in <paramref name="selectors"/>, so a
    /// caller controls column order without the exporter knowing the row type.
    /// </summary>
    byte[] Export<T>(
        IReadOnlyList<T> rows,
        IReadOnlyList<CsvColumn<T>> columns,
        string? filenameHint = null);
}

/// <summary>One output column: its heading and how to read the value from a row.</summary>
public sealed record CsvColumn<T>(string Header, Func<T, string?> Value);

/// <summary>
/// CSV writer.
/// <para>
/// Hand-written rather than pulled from a library because the escaping rules are short and the
/// failure modes are specific: a course code containing a comma, a student's name containing a
/// quote, or a cell starting with <c>=</c> and being executed as a formula when the finance
/// officer opens the file in Excel. All three are handled below.
/// </para>
/// <para>
/// Also writes a UTF-8 BOM. Without it Excel on Windows misreads non-ASCII student names, which
/// is the single most common way a generated report looks wrong.
/// </para>
/// </summary>
public sealed class CsvExporter : ICsvExporter
{
    /// <summary>Excel's text limit. Beyond this the cell is truncated by the app, not the reader.</summary>
    private const int MaxCellLength = 32_000;

    public byte[] Export<T>(
        IReadOnlyList<T> rows,
        IReadOnlyList<CsvColumn<T>> columns,
        string? filenameHint = null)
    {
        if (columns.Count == 0)
        {
            throw new ArgumentException("At least one column is required.", nameof(columns));
        }

        var builder = new StringBuilder();

        builder.AppendLine(string.Join(",", columns.Select(c => Escape(c.Header))));

        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", columns.Select(c => Escape(c.Value(row)))));
        }

        // Preamble only. Stripping the filename hint here would mean the exporter needed to know
        // about content-disposition, which is a transport concern belonging to the controller.
        _ = filenameHint;

        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        // The preamble is prepended by hand. Encoding.GetBytes ignores EncoderPreamble — only a
        // StreamWriter emits it — so trusting the flag here produces a file with no BOM at all,
        // and Excel then misreads every non-ASCII student name.
        var preamble = encoding.GetPreamble();
        var body = encoding.GetBytes(builder.ToString());

        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);

        return result;
    }

    /// <summary>
    /// Quotes a field when it contains a delimiter, quote or newline, doubling any embedded
    /// quotes per RFC 4180. A formula-leading cell is prefixed with an apostrophe so a
    /// spreadsheet treats it as text — otherwise a student named <c>=cmd|...</c> would execute
    /// when the finance officer opens the export.
    /// </summary>
    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var text = value.Length > MaxCellLength ? value[..MaxCellLength] : value;

        // Neutralise formula injection on the leading character.
        if (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        var needsQuoting = text.Contains(',')
                           || text.Contains('"')
                           || text.Contains('\n')
                           || text.Contains('\r')
                           || text.StartsWith(' ');

        return needsQuoting
            ? '"' + text.Replace("\"", "\"\"") + '"'
            : text;
    }

    /// <summary>
    /// Formats a value for a spreadsheet cell. Invariant culture throughout: a machine set to a
    /// comma-decimal locale would otherwise emit "1.234,56" and silently corrupt every amount.
    /// </summary>
    public static string Money(decimal value) => value.ToString("C0", CultureInfo.InvariantCulture);

    public static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Date(DateTime value) => value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}