using System;
using System.Linq;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class DocumentTableTests
{
    private static string[] Alignments(DocumentTable table) => table.ColumnStyles.Select(style =>
        style.Contains("text-align:center", StringComparison.Ordinal) ? "center"
        : style.Contains("text-align:right", StringComparison.Ordinal) ? "right"
        : style.Contains("text-align:left", StringComparison.Ordinal) ? "left" : "").ToArray();

    private static string BuildTable(int dataRows, int columns)
    {
        var header = "| " + string.Join(" | ", Enumerable.Range(0, columns).Select(i => "H" + i)) + " |";
        var separator = "| " + string.Join(" | ", Enumerable.Repeat("---", columns)) + " |";
        var body = string.Join("\n", Enumerable.Range(0, dataRows)
            .Select(_ => "| " + string.Join(" | ", Enumerable.Repeat("x", columns)) + " |"));
        return header + "\n" + separator + "\n" + body;
    }

    [Fact]
    public void ReadingExportPreservesWideAndLongTablesAndQuotesCsvCells()
    {
        var raw = BuildTable(120, 25) + "\n| =cmd | a,b | say \"hi\" |";
        Assert.Null(DocumentTable.TryParse(raw));
        var table = DocumentTable.ParseForExport(raw)!;
        Assert.Equal(122, table.Rows.Length);
        Assert.All(table.Rows, row => Assert.Equal(25, row.Length));
        var lines = table.ToCsv().Split("\r\n");
        Assert.EndsWith("\"H24\"", lines[0]);
        Assert.StartsWith("\"'=cmd\",\"a,b\",\"say \"\"hi\"\"\"", lines[^1]);
    }

    [Fact]
    public void PlainTable_ParsesWithWidthsOnly()
    {
        var table = DocumentTable.TryParse("| A | B |\n| --- | --- |\n| 1 | 2 |")!;
        Assert.NotNull(table);
        Assert.Equal(2, table.Rows.Length);
        Assert.StartsWith("width:", table.ColumnStyles[0]);
        Assert.EndsWith("%;", table.ColumnStyles[0]);
        Assert.DoesNotContain("text-align", table.ColumnStyles[0]);
        Assert.Equal(table.Rows[0], table.Plain![0]);
    }

    [Fact]
    public void ColumnWidths_FollowMaxContentShare()
    {
        var table = DocumentTable.TryParse("| 时间 | 地点 | 说明 |\n| --- | --- | --- |\n| 09:00 | 人民公园 | 喝一碗盖碗茶 |\n| 14:00 | 宽窄巷子 | 沿青砖小巷慢慢走 |")!;
        Assert.Equal(22.7675, ParseWidth(table.ColumnStyles[0]), 3);
        Assert.Equal(29.3479, ParseWidth(table.ColumnStyles[1]), 3);
        Assert.Equal(47.8845, ParseWidth(table.ColumnStyles[2]), 3);
    }

    private static double ParseWidth(string style)
    {
        var start = style.IndexOf(':') + 1;
        var end = style.IndexOf('%', start);
        return double.Parse(style[start..end], System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void InlineFormatting_CellsParseKeepingRawText()
    {
        var raw = "| Name | Value |\n| --- | --- |"
            + "\n| **bold** | `a|b` |"
            + "\n| [link](https://x.y) | $x^2$ |"
            + "\n| ~~strike~~ | <span style=\"color:red\">z</span> |"
            + "\n| plain | 42 |";
        var table = DocumentTable.TryParse(raw)!;
        Assert.NotNull(table);
        Assert.All(table.Rows, row => Assert.Equal(2, row.Length));
        Assert.Equal("**bold**", table.Rows[1][0]);
        Assert.Equal("`a|b`", table.Rows[1][1]);
        Assert.Equal("[link](https://x.y)", table.Rows[2][0]);
        Assert.Equal("$x^2$", table.Rows[2][1]);
        Assert.Equal("<span style=\"color:red\">z</span>", table.Rows[3][1]);
        Assert.Equal("bold", table.Plain![1][0]);
        Assert.Equal("a|b", table.Plain[1][1]);
        Assert.Equal("link", table.Plain[2][0]);
        Assert.Equal("x^2", table.Plain[2][1]);
        Assert.Equal("strike", table.Plain[3][0]);
        Assert.Equal("z", table.Plain[3][1]);
        Assert.Equal("plain", table.Plain[4][0]);
        Assert.Equal("42", table.Plain[4][1]);
        Assert.Equal(table.Rows[4], table.Plain[4]);
    }

    [Fact]
    public void EscapedPipe_StaysSingleCell()
    {
        var table = DocumentTable.TryParse("| a \\| b |\n| --- |\n| 1 |")!;
        Assert.Single(table.Rows[0]);
        Assert.Equal("a \\| b", table.Rows[0][0]);
        Assert.Equal("a | b", table.Plain![0][0]);
    }

    [Fact]
    public void MathPipe_StaysSingleCell()
    {
        var table = DocumentTable.TryParse("| f |\n| --- |\n| $a \\| b$ |")!;
        Assert.Single(table.Rows[1]);
        Assert.Equal("$a \\| b$", table.Rows[1][0]);
    }

    [Fact]
    public void AlignedSeparator_ParsesAlignmentOrder()
    {
        var table = DocumentTable.TryParse("| A | B | C | D |\n| :--- | :---: | ---: | --- |\n| 1 | 2 | 3 | 4 |")!;
        Assert.Equal(new[] { "left", "center", "right", "" }, Alignments(table));
    }

    [Fact]
    public void MixedMatrix_FormatsAndAlignmentTogether()
    {
        var raw = "| Left | Center | Right |\n| :--- | :---: | ---: |\n| **b** | `x|y` | [l](u) |";
        var table = DocumentTable.TryParse(raw)!;
        Assert.Equal(new[] { "left", "center", "right" }, Alignments(table));
        Assert.Equal("**b**", table.Rows[1][0]);
        Assert.Equal("`x|y`", table.Rows[1][1]);
        Assert.Equal("[l](u)", table.Rows[1][2]);
    }

    [Fact]
    public void Serialize_ReparseRoundtripRestoresRowsAndAlignment()
    {
        var table = DocumentTable.TryParse("| A | B | C | D |\n| :--- | :---: | ---: | --- |\n| 1 | 2 | 3 | 4 |")!;
        var text = DocumentTableOperations.Serialize(table);
        var again = DocumentTable.TryParse(text)!;
        Assert.Equal(table.Rows, again.Rows);
        Assert.Equal(Alignments(table), Alignments(again));
        Assert.Contains(":---", text);
        Assert.Contains(":---:", text);
        Assert.Contains("---:", text);
    }

    [Fact]
    public void Serialize_PreservesRichCellText()
    {
        var table = DocumentTable.TryParse("| N | V |\n| --- | --- |\n| **b** | `a|b` |")!;
        var text = DocumentTableOperations.Serialize(table);
        Assert.Contains("**b**", text);
        Assert.Contains("`a|b`", text);
        var again = DocumentTable.TryParse(text)!;
        Assert.Equal(table.Rows, again.Rows);
    }

    [Fact]
    public void RaggedRows_PaddedToHeaderColumns()
    {
        var table = DocumentTable.TryParse("| A | B |\n| --- | --- |\n| 1 |")!;
        Assert.Equal(new[] { "1", "" }, table.Rows[1]);
    }

    [Fact]
    public void InvalidSeparator_ReturnsNull()
    {
        Assert.Null(DocumentTable.TryParse("| A | B |\n| x | y |\n| 1 | 2 |"));
        Assert.Null(DocumentTable.TryParse("| A | B |\n| --- |"));
        Assert.Null(DocumentTable.TryParse("| A | B |\n| : | : |"));
    }

    [Fact]
    public void TooFewLines_ReturnsNull()
    {
        Assert.Null(DocumentTable.TryParse("| A |"));
        Assert.Null(DocumentTable.TryParse("no table"));
        Assert.Null(DocumentTable.TryParse(""));
    }

    [Fact]
    public void LineLimit_UpperBoundRejected()
    {
        Assert.NotNull(DocumentTable.TryParse(BuildTable(98, 2)));
        Assert.Null(DocumentTable.TryParse(BuildTable(99, 2)));
    }

    [Fact]
    public void ColumnLimit_UpperBoundRejected()
    {
        var wide = DocumentTable.TryParse(BuildTable(1, 24))!;
        Assert.Equal(24, wide.Rows[0].Length);
        Assert.Null(DocumentTable.TryParse(BuildTable(1, 25)));
    }

    [Fact]
    public void DashCountsParseAsWidthHints()
    {
        var table = DocumentTable.TryParse("| 短 | 长 |\n| --- | ---------- |\n| a | b |")!;
        Assert.Equal(new[] { 3, 10 }, table.ColumnDashes);
    }

    [Fact]
    public void DashHintsWidenColumnShare()
    {
        var plain = DocumentTable.TryParse("| A | B |\n| --- | --- |\n| alpha | beta |")!;
        var hinted = DocumentTable.TryParse("| A | B |\n| --- | -------------------- |\n| alpha | beta |")!;
        Assert.True(WidthPercent(hinted, 1) > WidthPercent(plain, 1));
        Assert.True(WidthPercent(hinted, 0) < WidthPercent(plain, 0));
    }

    [Fact]
    public void SerializePreservesDashCounts()
    {
        var table = DocumentTable.TryParse("| A | B |\n| --- | -------- |\n| 1 | 2 |")!;
        var serialized = DocumentTableOperations.Serialize(table);
        Assert.Contains("| -------- |", serialized, StringComparison.Ordinal);
        Assert.Contains("| --- |", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void ResizeColumnWritesDashRunAndKeepsAlignment()
    {
        var table = DocumentTable.TryParse("| A | B |\n| :--- | ---: |\n| 1 | 2 |")!;
        var resized = table.ResizeColumn(1, 20)!;
        Assert.Contains("| ---: |".Replace("---", new string('-', 20)), resized, StringComparison.Ordinal);
        Assert.Contains(":---", resized, StringComparison.Ordinal);
        var reparsed = DocumentTable.TryParse(resized)!;
        Assert.Equal(20, reparsed.ColumnDashes![1]);
        Assert.Equal(3, reparsed.ColumnDashes[0]);
        Assert.Null(table.ResizeColumn(0, 3));
    }

    private static double WidthPercent(DocumentTable table, int column)
    {
        var style = table.ColumnStyles[column];
        var value = style["width:".Length..].Split(';')[0].TrimEnd('%');
        return double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
