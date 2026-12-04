using System.Text;

namespace Mdms.Api.Features.Imports;

/// <summary>
/// A small RFC 4180 reader: comma separated, double quotes around cells with commas, quotes or
/// line breaks ("" is a quote inside a quoted cell). Each record keeps the line it starts on.
/// </summary>
public static class CsvTable
{
    public sealed record Record(int Line, IReadOnlyList<string> Cells);

    public static List<Record> Parse(string text)
    {
        var records = new List<Record>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        int line = 1, recordLine = 1;

        void EndCell()
        {
            cells.Add(cell.ToString());
            cell.Clear();
        }

        void EndRecord()
        {
            EndCell();
            // Blank lines (one empty cell) are skipped.
            if (cells.Count > 1 || cells[0].Trim().Length > 0) records.Add(new Record(recordLine, cells.ToList()));
            cells.Clear();
            recordLine = line;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else
                {
                    if (c == '\n') line++;
                    cell.Append(c);
                }
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == ',') EndCell();
            else if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') { }
            else if (c is '\n' or '\r')
            {
                line++;
                EndRecord();
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || cells.Count > 0) EndRecord();
        return records;
    }
}
