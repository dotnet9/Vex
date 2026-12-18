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
}

public sealed record TableMutation(string[][] Rows, string[] ColumnStyles, int Row, int Column);

public static class DocumentTableOperations
{
    public static TableMutation? Apply(DocumentTable table, TableAction action, int row, int column)
    {
        var rows = table.Rows.Select(current => current.ToArray()).ToArray();
        var styles = table.ColumnStyles.ToArray();
        var columns = styles.Length;

        if (row < 0 || row >= rows.Length || column < 0 || column >= columns) return null;
        switch (action)
        {
            case TableAction.RowAbove or TableAction.RowBelow:
                {
                    var at = action == TableAction.RowAbove ? row : row + 1;
                    rows = rows.Take(at).Concat([Enumerable.Repeat(string.Empty, columns).ToArray()]).Concat(rows.Skip(at)).ToArray();
                    break;
                }
            case TableAction.RowDelete:
                if (rows.Length <= 1) return null;
                rows = rows.Where((_, index) => index != row).ToArray();
                row = Math.Min(row, rows.Length - 1);
                break;
            case TableAction.RowUp or TableAction.RowDown:
                {
                    if (action == TableAction.RowUp && row == 0) return null;
                    if (action == TableAction.RowDown && row == rows.Length - 1) return null;
                    var next = action == TableAction.RowUp ? row - 1 : row + 1;
                    (rows[row], rows[next]) = (rows[next], rows[row]);
                    row = next;
                    break;
                }
            case TableAction.ColBefore or TableAction.ColAfter:
                {
                    var at = action == TableAction.ColBefore ? column : column + 1;
                    rows = rows.Select(current => current.Take(at).Concat([""]).Concat(current.Skip(at)).ToArray()).ToArray();
                    styles = styles.Take(at).Concat([""]).Concat(styles.Skip(at)).ToArray();
                    column = at;
                    break;
                }
            case TableAction.ColDelete:
                if (columns <= 1) return null;
                rows = rows.Select(current => current.Where((_, index) => index != column).ToArray()).ToArray();
                styles = styles.Where((_, index) => index != column).ToArray();
                column = Math.Min(column, styles.Length - 1);
                break;
            case TableAction.ColLeft or TableAction.ColRight:
                {
                    var next = action == TableAction.ColLeft ? column - 1 : column + 1;
                    if (next < 0 || next >= columns) return null;
                    foreach (var current in rows) (current[column], current[next]) = (current[next], current[column]);
                    (styles[column], styles[next]) = (styles[next], styles[column]);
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
            default:
                return null;
        }

        return new TableMutation(rows, styles, row, column);
    }

    public static string Serialize(DocumentTable table)
    {
        var separators = table.ColumnStyles.Select(style => style switch
        {
            "left" => ":---",
            "center" => ":---:",
            "right" => "---:",
            _ => "---",
        }).ToArray();
        var rows = new List<string[]> { table.Rows[0], separators };
        rows.AddRange(table.Rows.Skip(1));
        var widths = separators.Select((_, i) => Math.Max(3, rows.Max(row => (row.ElementAtOrDefault(i) ?? "").Length))).ToArray();
        return string.Join("\n", rows.Select(row => "| " + string.Join(" | ",
            widths.Select((width, i) => (row.ElementAtOrDefault(i) ?? "").PadRight(width))) + " |"));
    }
}
