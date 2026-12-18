namespace Vex.Modules.Workspace.Services;

public sealed record TableDimensions(int Rows, int Columns)
{
    public bool IsValid => Rows is >= 1 and <= 100 && Columns is >= 1 and <= 20;

    public static TableDimensions? Parse(string rows, string columns) =>
        int.TryParse(rows, out var r) && int.TryParse(columns, out var c)
            && new TableDimensions(r, c) is { IsValid: true } dimensions ? dimensions : null;
}

public static class MarkdownTableInsertion
{
    public static string Create(TableDimensions size, Func<int, string> columnTitle)
    {
        if (!size.IsValid)
            throw new ArgumentOutOfRangeException(nameof(size));
        var lines = new List<string>
        {
            "| " + string.Join(" | ", Enumerable.Range(1, size.Columns).Select(columnTitle)) + " |",
            "| " + string.Join(" | ", Enumerable.Repeat("---", size.Columns)) + " |"
        };
        for (var row = 0; row < size.Rows; row++)
            lines.Add("| " + string.Join(" | ", Enumerable.Repeat("", size.Columns)) + " |");
        return string.Join('\n', lines);
    }

    public static string AtSelection(string document, int start, int length, string table)
    {
        var before = document[..start];
        var after = document[(start + length)..];
        var newline = document.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var prefix = before.Length == 0 || before.EndsWith(newline + newline, StringComparison.Ordinal) ? ""
            : before.EndsWith(newline, StringComparison.Ordinal) ? newline : newline + newline;
        var suffix = after.StartsWith(newline + newline, StringComparison.Ordinal) ? ""
            : after.StartsWith(newline, StringComparison.Ordinal) ? newline : newline + newline;
        return prefix + table.ReplaceLineEndings(newline) + suffix;
    }
}
