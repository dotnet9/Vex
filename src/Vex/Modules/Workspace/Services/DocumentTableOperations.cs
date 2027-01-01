using System;
using System.Collections.Generic;
using System.Linq;

namespace Vex.Modules.Workspace.Services;

public enum TableAction
{
    RowAbove,
    RowBelow,
    RowDelete,
    RowUp,
    RowDown,
    ColBefore,
    ColAfter,
    ColDelete,
    ColLeft,
    ColRight,
    AlignLeft,
    AlignCenter,
    AlignRight,
    ColSortAsc,
    ColSortDesc,
    CellClear,
    ToParagraph,
    TableCopy,
    TableFormat,
    TableDelete,
    TableCsv,
    TableInsert,
}

public sealed record TableMutation(string[][] Rows, string[] ColumnStyles, int Row, int Column,
    string? Raw = null, string[][]? Plain = null, int[]? ColumnDashes = null);

public static class DocumentTableOperations
{
    public static string? EditCell(DocumentTable table, int row, int column, string value)
    {
        if (row < 0 || row >= table.Rows.Length || column < 0 || column >= table.ColumnStyles.Length) return null;
        var replacement = value.ReplaceLineEndings("<br>");
        if (table.Rows[row][column] == replacement) return table.Markdown;
        var escaped = new System.Text.StringBuilder();
        var slash = false;
        foreach (var character in replacement)
        {
            if (character == '|' && !slash) escaped.Append('\\');
            escaped.Append(character);
            slash = character == '\\' && !slash;
        }
        if (slash) escaped.Append('\\');
        var newline = table.Markdown.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = table.Markdown.ReplaceLineEndings("\n").Split('\n');
        var cells = table.Rows[row].ToArray();
        cells[column] = escaped.ToString();
        var index = row == 0 ? 0 : row + 1;
        lines[index] = "| " + string.Join(" | ", cells) + " |";
        var output = string.Join(newline, lines);
        if (DocumentTable.TryParse(output) is not { } parsed || !parsed.Rows[row].SequenceEqual(cells)) return null;
        return output;
    }

    public static TableMutation? Apply(DocumentTable table, TableAction action, int row, int column)
    {
        var rows = table.Rows.Select(current => current.ToArray()).ToArray();
        var styles = table.ColumnStyles.ToArray();
        var plain = table.Plain?.Select(current => current.ToArray()).ToArray();
        var dashes = table.ColumnDashes?.ToArray();
        var columns = styles.Length;

        if (row < 0 || row >= rows.Length || column < 0 || column >= columns) return null;
        switch (action)
        {
            case TableAction.RowAbove or TableAction.RowBelow:
                {
                    var at = action == TableAction.RowAbove ? row : row + 1;
                    rows = InsertRow(rows, at, columns);
                    plain = plain is null ? null : InsertRow(plain, at, columns);
                    break;
                }
            case TableAction.RowDelete:
                if (rows.Length <= 1) return null;
                rows = rows.Where((_, index) => index != row).ToArray();
                plain = plain is null ? null : plain.Where((_, index) => index != row).ToArray();
                row = Math.Min(row, rows.Length - 1);
                break;
            case TableAction.RowUp or TableAction.RowDown:
                {
                    if (action == TableAction.RowUp && row == 0) return null;
                    if (action == TableAction.RowDown && row == rows.Length - 1) return null;
                    var next = action == TableAction.RowUp ? row - 1 : row + 1;
                    (rows[row], rows[next]) = (rows[next], rows[row]);
                    if (plain is not null) (plain[row], plain[next]) = (plain[next], plain[row]);
                    row = next;
                    break;
                }
            case TableAction.ColBefore or TableAction.ColAfter:
                {
                    var at = action == TableAction.ColBefore ? column : column + 1;
                    rows = rows.Select(current => InsertCell(current, at)).ToArray();
                    styles = InsertCell(styles, at);
                    if (dashes is not null) dashes = InsertDash(dashes, at);
                    plain = plain is null ? null : plain.Select(current => InsertCell(current, at)).ToArray();
                    column = at;
                    break;
                }
            case TableAction.ColDelete:
                if (columns <= 1) return null;
                rows = rows.Select(current => current.Where((_, index) => index != column).ToArray()).ToArray();
                styles = styles.Where((_, index) => index != column).ToArray();
                if (dashes is not null) dashes = dashes.Where((_, index) => index != column).ToArray();
                plain = plain is null
                    ? null
                    : plain.Select(current => current.Where((_, index) => index != column).ToArray()).ToArray();
                column = Math.Min(column, styles.Length - 1);
                break;
            case TableAction.ColLeft or TableAction.ColRight:
                {
                    var next = action == TableAction.ColLeft ? column - 1 : column + 1;
                    if (next < 0 || next >= columns) return null;
                    foreach (var current in rows) (current[column], current[next]) = (current[next], current[column]);
                    if (plain is not null)
                    {
                        foreach (var current in plain) (current[column], current[next]) = (current[next], current[column]);
                    }
                    (styles[column], styles[next]) = (styles[next], styles[column]);
                    if (dashes is not null) (dashes[column], dashes[next]) = (dashes[next], dashes[column]);
                    column = next;
                    break;
                }
            case TableAction.AlignLeft:
                styles[column] = "left";
                break;
            case TableAction.AlignCenter:
                styles[column] = "center";
                break;
            case TableAction.AlignRight:
                styles[column] = "right";
                break;
            case TableAction.ColSortAsc or TableAction.ColSortDesc:
                {
                    if (rows.Length <= 1) return null;
                    var head = rows[0];
                    var headPlain = plain is null ? null : plain[0];
                    var body = rows.Skip(1).Select((current, index) => (Current: current, Index: index))
                        .OrderBy(pair => pair.Current[column], TableCellComparer.Instance)
                        .ToArray();
                    if (action == TableAction.ColSortDesc) body = body.Reverse().ToArray();
                    rows = new[] { head }.Concat(body.Select(pair => pair.Current)).ToArray();
                    if (plain is not null)
                    {
                        plain = new[] { headPlain! }.Concat(body.Select(pair => plain[pair.Index + 1])).ToArray();
                    }
                    row = 1;
                    break;
                }
            case TableAction.CellClear:
                rows[row][column] = string.Empty;
                if (plain is not null) plain[row][column] = string.Empty;
                break;
            case TableAction.ToParagraph:
                return new TableMutation(rows, styles, row, column, ToParagraph(rows), plain, dashes);
            case TableAction.TableCopy or TableAction.TableFormat:
                return new TableMutation(rows, styles, row, column, SerializeText(rows, styles, dashes), plain, dashes);
            case TableAction.TableDelete:
                return new TableMutation(rows, styles, row, column, string.Empty, plain, dashes);
            case TableAction.TableCsv:
                return new TableMutation(rows, styles, row, column,
                    new DocumentTable(table.Markdown, rows, styles).ToCsv(), plain, dashes);
            case TableAction.TableInsert:
                return new TableMutation(rows, styles, row, column,
                    MarkdownTableInsertion.Create(new TableDimensions(3, 3), _ => string.Empty), plain, dashes);
            default:
                return null;
        }

        return new TableMutation(rows, styles, row, column, null, plain, dashes);
    }

    private static int[] InsertDash(int[] dashes, int at) =>
        dashes.Take(at).Concat([3]).Concat(dashes.Skip(at)).ToArray();

    private static string[][] InsertRow(string[][] rows, int at, int columns) =>
        rows.Take(at).Concat([Enumerable.Repeat(string.Empty, columns).ToArray()]).Concat(rows.Skip(at)).ToArray();

    private static string[] InsertCell(string[] cells, int at) =>
        cells.Take(at).Concat([""]).Concat(cells.Skip(at)).ToArray();

    private static string SerializeText(string[][] rows, string[] styles, int[]? dashes = null) =>
        Serialize(new DocumentTable(string.Empty, rows, styles, null, dashes));

    private static string ToParagraph(string[][] rows) =>
        string.Join("\n", rows.Select(current => string.Join(" ", current)));

    public static string Serialize(DocumentTable table)
    {
        var separators = table.ColumnStyles.Select((style, index) =>
        {
            var count = Math.Max(3, table.ColumnDashes is { } dashes && index < dashes.Length ? dashes[index] : 3);
            var body = new string('-', count);
            return AlignmentOf(style) switch
            {
                "left" => ":" + body,
                "center" => ":" + body + ":",
                "right" => body + ":",
                _ => body,
            };
        }).ToArray();
        var rows = new List<string[]> { table.Rows[0], separators };
        rows.AddRange(table.Rows.Skip(1));
        var widths = separators.Select((_, i) => Math.Max(3, rows.Max(row => (row.ElementAtOrDefault(i) ?? "").Length))).ToArray();
        return string.Join("\n", rows.Select(row => "| " + string.Join(" | ",
            widths.Select((width, i) => (row.ElementAtOrDefault(i) ?? "").PadRight(width))) + " |"));
    }

    private static string AlignmentOf(string style) => style switch
    {
        "left" or "center" or "right" => style,
        _ => style.Contains("text-align:center", StringComparison.Ordinal) ? "center"
            : style.Contains("text-align:right", StringComparison.Ordinal) ? "right"
            : style.Contains("text-align:left", StringComparison.Ordinal) ? "left"
            : string.Empty,
    };
}
