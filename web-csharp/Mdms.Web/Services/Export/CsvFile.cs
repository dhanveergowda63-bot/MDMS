using System.Globalization;
using System.Text;
using Mdms.Web.Ui;

namespace Mdms.Web.Services.Export;

/// <summary>
/// Builds a CSV download: comma separated, CRLF lines, UTF-8 with a BOM (so Excel shows ₹ and
/// non-English names). Text cells that start with = + - @ (or a tab / carriage return) get a leading
/// quote, so a spreadsheet never runs them as a formula (CSV injection).
/// </summary>
public sealed class CsvFile
{
    private readonly StringBuilder _text = new();

    public CsvFile(params string[] header) => Row(header);

    public CsvFile Row(params object?[] cells)
    {
        _text.AppendJoin(',', cells.Select(Cell)).Append("\r\n");
        return this;
    }

    public byte[] ToBytes() => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(_text.ToString())];

    /// <summary>"MDMS-meters-2026-12-05.csv" (date in India time).</summary>
    public static string FileName(string what, DateTimeOffset now) =>
        $"MDMS-{what}-{Format.ToIndia(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.csv";

    public static string Cell(object? value)
    {
        string text = value switch
        {
            null => "",
            string s => Neutralise(s),
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset t => Format.ToIndia(t).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => Neutralise(value.ToString() ?? ""),
        };
        bool quote = text.IndexOfAny([',', '"', '\r', '\n']) >= 0 || text != text.Trim();
        return quote ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }

    // Numbers and dates are written by us; only text can carry a formula.
    private static string Neutralise(string s) =>
        s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + s : s;
}
