using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentTable(string Markdown, string[][] Rows, string[] ColumnStyles, string[][]? Plain = null, int[]? ColumnDashes = null)
{
    private const string RichCharacters = "*_`[]<>$\\~=^&{";
    private const int MaxLines = 100;
    private const int MaxColumns = 24;
    private static readonly Regex InlineImage = new(@"!\[([^\]]*)\]\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex InlineLink = new(@"\[([^\]]*)\]\(([^)]*)\)", RegexOptions.Compiled);
    private static readonly Regex InlineCode = new(@"(`+)([^`]*?)\1", RegexOptions.Compiled);
    private static readonly Regex InlineMath = new(@"\$\$?(.+?)\$\$?", RegexOptions.Compiled);
    private static readonly Regex Bold = new(@"(?<![\*_\w])(\*\*|__)([^*_]+?)\1(?![\*_\w])", RegexOptions.Compiled);
    private static readonly Regex Italic = new(@"(?<![\*_\w])([\*_])([^*_]+?)\1(?![\*_\w])", RegexOptions.Compiled);
    private static readonly Regex Strikethrough = new(@"~~([^~]+?)~~", RegexOptions.Compiled);
    private static readonly Regex HtmlTag = new(@"<[^<>]*>", RegexOptions.Compiled);
    private static readonly Regex EscapeSequence = new(@"\\(.)", RegexOptions.Compiled);

    public static DocumentTable? TryParse(string raw) => ParseTable(raw, true);

    internal static DocumentTable? ParseForExport(string raw) => ParseTable(raw, false);

    private static DocumentTable? ParseTable(string raw, bool forDisplay)
    {
        var lines = raw.ReplaceLineEndings("\n").Split('\n');
        if (lines.Length < 2 || forDisplay && lines.Length > MaxLines) return null;
        var head = SplitCells(lines[0]);
        var columns = head.Count;
        if (columns < 1 || forDisplay && columns > MaxColumns) return null;
        var separators = SplitCells(lines[1]);
        if (separators.Count != columns || separators.Any(cell => !IsSeparator(cell))) return null;
        var alignments = separators.Select(Alignment).ToArray();
        var rows = new[] { head.ToArray() }
            .Concat(lines.Skip(2).Select(line => PaddedCells(SplitCells(line), columns)))
            .ToArray();
        if (!forDisplay) return new DocumentTable(raw, rows, []);
        var dashes = separators.Select(cell => cell.Count(current => current == '-')).ToArray();
        var weights = Enumerable.Range(0, columns)
            .Select(i => Math.Max(rows.Max(row => row[i].Sum(CellUnits)) + 2.333, dashes[i]))
            .ToArray();
        var sum = weights.Sum();
        var styles = weights.Select((weight, index) => "width:"
                + (100d * weight / sum).ToString("0.####", CultureInfo.InvariantCulture) + "%;"
                + (alignments[index].Length == 0 ? "" : "text-align:" + alignments[index] + ";"))
            .ToArray();
        var plain = rows.Select(row => row.Select(ToPlain).ToArray()).ToArray();
        return new DocumentTable(raw, rows, styles, plain, dashes);
    }

    private static double CellUnits(char c)
    {
        if (c > 0x2E80) return 1.0;
        if (char.IsAsciiLetterOrDigit(c)) return 0.56;
        return c == ' ' ? 0.28 : 0.34;
    }

    private static List<string> SplitCells(string line)
    {
        var cells = new List<string>();        var value = new StringBuilder();
        var ticks = 0;
        var math = 0;
        for (var i = 0; i < line.Length; i++)
        {
            var current = line[i];
            if (current == '\\' && i + 1 < line.Length)
            {
                value.Append(current).Append(line[++i]);
                continue;
            }
            if (current == '`')
            {
                var count = 1;
                while (i + count < line.Length && line[i + count] == '`') count++;
                if (ticks == 0) ticks = count;
                else if (ticks == count) ticks = 0;
                value.Append('`', count);
                i += count - 1;
                continue;
            }
            if (current == '$')
            {
                var count = 1;
                while (i + count < line.Length && line[i + count] == '$') count++;
                if (math == 0) math = count;
                else if (math == count) math = 0;
                value.Append('$', count);
                i += count - 1;
                continue;
            }
            if (current == '|' && ticks == 0 && math == 0)
            {
                cells.Add(value.ToString().Trim());
                value.Clear();
                continue;
            }
            value.Append(current);
        }
        cells.Add(value.ToString().Trim());
        var trimmed = line.Trim();
        if (trimmed.StartsWith('|') && cells.Count > 0) cells.RemoveAt(0);
        if (trimmed.EndsWith('|') && cells.Count > 0 && cells[^1].Length == 0) cells.RemoveAt(cells.Count - 1);
        return cells;
    }

    private static string[] PaddedCells(List<string> cells, int columns) =>
        Enumerable.Range(0, columns).Select(index => index < cells.Count ? cells[index] : string.Empty).ToArray();

    private static bool IsSeparator(string cell)
    {
        if (cell.Length == 0) return false;
        var start = cell[0] == ':' ? 1 : 0;
        var end = cell.Length - (cell[^1] == ':' ? 1 : 0);
        return end > start && cell[start..end].All(current => current == '-');
    }

    private static string Alignment(string cell) => cell[0] == ':'
        ? cell[^1] == ':' ? "center" : "left"
        : cell[^1] == ':' ? "right" : string.Empty;

    private static string ToPlain(string cell)
    {
        if (cell.AsSpan().IndexOfAny(RichCharacters) < 0) return cell;
        var text = InlineCode.Replace(cell, "$2");
        text = InlineImage.Replace(text, "$1");
        text = InlineLink.Replace(text, "$1");
        text = InlineMath.Replace(text, "$1");
        text = Bold.Replace(text, "$2");
        text = Italic.Replace(text, "$2");
        text = Strikethrough.Replace(text, "$1");
        text = HtmlTag.Replace(text, string.Empty);
        text = EscapeSequence.Replace(text, "$1");
        return text.Trim();
    }

    public Task ExportAsync(string path) => File.WriteAllTextAsync(path, ToCsv(), new UTF8Encoding(true));

    public string? ResizeColumn(int column, int dashes)
    {
        if (column < 0 || column >= ColumnStyles.Length) return null;
        var newline = Markdown.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = Markdown.ReplaceLineEndings("\n").Split('\n');
        if (lines.Length < 2) return null;
        var cells = SplitCells(lines[1]);
        if (column >= cells.Count) return null;
        var cell = cells[column].Trim();
        var left = cell.StartsWith(':') ? ":" : string.Empty;
        var right = cell.Length > 1 && cell.EndsWith(':') ? ":" : string.Empty;
        cells[column] = left + new string('-', Math.Clamp(dashes, 3, 400)) + right;
        lines[1] = "| " + string.Join(" | ", cells) + " |";
        var output = string.Join(newline, lines);
        return output == Markdown ? null : output;
    }

    public string ToCsv() => string.Join("\r\n", Rows.Select(row => string.Join(",", row.Select(Escape))));

    private static string Escape(string cell)
    {
        if (cell.Length != 0 && cell[0] is '=' or '+' or '-' or '@') cell = "'" + cell;
        return "\"" + cell.Replace("\"", "\"\"") + "\"";
    }
}
