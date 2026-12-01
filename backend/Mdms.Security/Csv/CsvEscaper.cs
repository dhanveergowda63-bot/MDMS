using System.Text;

namespace Mdms.Security.Csv;

/// <summary>
/// Builds CSV cells that are safe to open in Excel or Sheets: blocks formula injection
/// (cells starting with = + - @ tab or CR) and quotes cells per RFC 4180.
/// </summary>
public static class CsvEscaper
{
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];
    private static readonly char[] NeedsQuotes = [',', '"', '\n', '\r'];

    public static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // A leading apostrophe makes spreadsheets treat the cell as text, not a formula.
        string safe = Array.IndexOf(FormulaStarts, value[0]) >= 0 ? "'" + value : value;

        return safe.IndexOfAny(NeedsQuotes) >= 0
            ? "\"" + safe.Replace("\"", "\"\"") + "\""
            : safe;
    }

    public static string Row(IEnumerable<string?> values) => string.Join(",", values.Select(Cell));

    /// <summary>Header row plus one line per item, CRLF line endings.</summary>
    public static string Write<T>(IEnumerable<string> headers, IEnumerable<T> rows, Func<T, IEnumerable<string?>> columns)
    {
        var sb = new StringBuilder();
        sb.Append(Row(headers)).Append("\r\n");
        foreach (T row in rows)
        {
            sb.Append(Row(columns(row))).Append("\r\n");
        }
        return sb.ToString();
    }
}
