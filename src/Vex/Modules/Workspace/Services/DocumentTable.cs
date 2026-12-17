using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentTable(string Markdown, string[][] Rows, string[] ColumnStyles)
{
    public static DocumentTable? TryParse(string raw)
    {
        if (raw.AsSpan().IndexOfAny("*_`[]<>$\\~") >= 0) return null;
        var lines = raw.ReplaceLineEndings("\n").Split('\n');
        if (lines.Length is < 2 or > 100 || lines[1].Contains(':')) return null;
        var rows = lines.Where((_, index) => index != 1)
            .Select(line => StripEdges(line.Trim()).Split('|', StringSplitOptions.TrimEntries))
            .ToArray();
        var columns = rows[0].Length;
        if (columns is < 1 or > 24 || rows.Any(row => row.Length != columns)) return null;
        var weights = Enumerable.Range(0, columns)
            .Select(i => Math.Max(4, rows.Max(row => row[i].Sum(c => c > 255 ? 2 : 1))) + 4)
            .ToArray();
        var sum = weights.Sum();
        return new DocumentTable(raw, rows, weights.Select(w =>
            "width:" + (100d * w / sum).ToString("0.####", CultureInfo.InvariantCulture) + "%;").ToArray());
    }

    private static string StripEdges(string line)
    {
        if (line.StartsWith('|')) line = line[1..];
        if (line.EndsWith('|')) line = line[..^1];
        return line;
    }

    public Task ExportAsync(string path) => File.WriteAllTextAsync(path, ToCsv(), new UTF8Encoding(true));

    public string ToCsv() => string.Join("\r\n", Rows.Select(row => string.Join(",", row.Select(Escape))));

    private static string Escape(string cell)
    {
        if (cell.Length != 0 && cell[0] is '=' or '+' or '-' or '@') cell = "'" + cell;
        return "\"" + cell.Replace("\"", "\"\"") + "\"";
    }
}
