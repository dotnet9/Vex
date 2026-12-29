using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class DocumentTableOperationsTests
{
    private static DocumentTable Sample() => new(
        "| A | B |\n| --- | --- |\n| 1 | 2 |\n| 3 | 4 |",
        [["A", "B"], ["1", "2"], ["3", "4"]],
        ["", ""]);

    [Fact]
    public void RowAbove_InsertsEmptyRowAtPosition()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.RowAbove, 1, 0)!;
        Assert.Equal(4, mutation.Rows.Length);
        Assert.Equal(new[] { "", "" }, mutation.Rows[1]);
        Assert.Equal("A", mutation.Rows[0][0]);
    }

    [Fact]
    public void RowBelow_InsertsAfterCurrent()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.RowBelow, 0, 0)!;
        Assert.Equal(new[] { "", "" }, mutation.Rows[1]);
        Assert.Equal("1", mutation.Rows[2][0]);
    }

    [Fact]
    public void RowDelete_RemovesTargetRow()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.RowDelete, 1, 0)!;
        Assert.Equal(2, mutation.Rows.Length);
        Assert.Equal("3", mutation.Rows[1][0]);
    }

    [Fact]
    public void RowDelete_SingleDataRowKeepsHeader()
    {
        var single = new DocumentTable("| A |\n| --- |\n| 1 |", [["A"], ["1"]], [""]);
        var mutation = DocumentTableOperations.Apply(single, TableAction.RowDelete, 1, 0)!;
        Assert.Single(mutation.Rows);
        Assert.Equal("A", mutation.Rows[0][0]);
    }

    [Fact]
    public void RowUp_SwapsWithPrevious()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.RowUp, 2, 0)!;
        Assert.Equal("3", mutation.Rows[1][0]);
        Assert.Equal("1", mutation.Rows[2][0]);
        Assert.Equal(1, mutation.Row);
    }

    [Fact]
    public void RowUp_OnHeaderReturnsNull()
    {
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.RowUp, 0, 0));
    }

    [Fact]
    public void ColBefore_InsertsEmptyColumn()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.ColBefore, 0, 1)!;
        Assert.Equal(3, mutation.ColumnStyles.Length);
        Assert.Equal("A", mutation.Rows[0][0]);
        Assert.Equal(string.Empty, mutation.Rows[0][1]);
        Assert.Equal("B", mutation.Rows[0][2]);
    }

    [Fact]
    public void ColDelete_RemovesTargetColumn()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.ColDelete, 0, 0)!;
        Assert.Single(mutation.ColumnStyles);
        Assert.Equal("B", mutation.Rows[0][0]);
    }

    [Fact]
    public void ColLeft_SwapsCellsAndStyles()
    {
        var styled = new DocumentTable("| a | b |\n| :--- | ---: |\n| 1 | 2 |",
            [["a", "b"], ["1", "2"]], ["left", "right"]);
        var mutation = DocumentTableOperations.Apply(styled, TableAction.ColRight, 0, 0)!;
        Assert.Equal("right", mutation.ColumnStyles[0]);
        Assert.Equal("left", mutation.ColumnStyles[1]);
        Assert.Equal("b", mutation.Rows[0][0]);
        Assert.Equal("a", mutation.Rows[0][1]);
    }

    [Fact]
    public void AlignCenter_SetsStyle()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.AlignCenter, 0, 1)!;
        Assert.Equal("center", mutation.ColumnStyles[1]);
    }

    [Fact]
    public void Serialize_RendersPaddedTable()
    {
        var text = DocumentTableOperations.Serialize(Sample());
        Assert.Contains("| A   | B   |", text);
        Assert.Contains("| --- | --- |", text);
        Assert.Contains("| 1   | 2   |", text);
    }

    [Fact]
    public void OutOfRange_ReturnsNull()
    {
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.RowAbove, 99, 0));
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.ColDelete, 0, 99));
    }

    private static DocumentTable Aligned() => DocumentTable.TryParse(
        "| A | B | C |\n| :--- | :---: | ---: |\n| 1 | 2 | 3 |")!;

    private static DocumentTable Rich() => DocumentTable.TryParse(
        "| N | V |\n| --- | :---: |\n| **b** | `a|b` |")!;

    private static string[] Alignments(DocumentTable table) => table.ColumnStyles.Select(style =>
        style.Contains("text-align:center", StringComparison.Ordinal) ? "center"
        : style.Contains("text-align:right", StringComparison.Ordinal) ? "right"
        : style.Contains("text-align:left", StringComparison.Ordinal) ? "left" : "").ToArray();

    private static DocumentTable Roundtrip(DocumentTable table, TableMutation mutation)
    {
        var text = DocumentTableOperations.Serialize(
            new DocumentTable(table.Markdown, mutation.Rows, mutation.ColumnStyles));
        return DocumentTable.TryParse(text)!;
    }

    [Fact]
    public void RowDown_SwapsWithNext()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.RowDown, 1, 0)!;
        Assert.Equal("3", mutation.Rows[1][0]);
        Assert.Equal("1", mutation.Rows[2][0]);
        Assert.Equal(2, mutation.Row);
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.RowDown, 2, 0));
    }

    [Fact]
    public void ColAfter_InsertsEmptyColumnRight()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.ColAfter, 0, 1)!;
        Assert.Equal(3, mutation.ColumnStyles.Length);
        Assert.Equal(new[] { "A", "B", "" }, mutation.Rows[0]);
        Assert.Equal(2, mutation.Column);
    }

    [Fact]
    public void ColLeft_SwapsWithPreviousColumn()
    {
        var styled = new DocumentTable("| a | b |\n| :--- | ---: |\n| 1 | 2 |",
            [["a", "b"], ["1", "2"]], ["left", "right"]);
        var mutation = DocumentTableOperations.Apply(styled, TableAction.ColLeft, 0, 1)!;
        Assert.Equal("b", mutation.Rows[0][0]);
        Assert.Equal("a", mutation.Rows[0][1]);
        Assert.Equal("right", mutation.ColumnStyles[0]);
        Assert.Equal("left", mutation.ColumnStyles[1]);
        Assert.Equal(0, mutation.Column);
        Assert.Null(DocumentTableOperations.Apply(styled, TableAction.ColLeft, 0, 0));
    }

    [Fact]
    public void AlignLeft_SetsStyle()
    {
        Assert.Equal("left", DocumentTableOperations.Apply(Sample(), TableAction.AlignLeft, 0, 1)!.ColumnStyles[1]);
    }

    [Fact]
    public void AlignRight_SetsStyle()
    {
        Assert.Equal("right", DocumentTableOperations.Apply(Sample(), TableAction.AlignRight, 0, 1)!.ColumnStyles[1]);
    }

    [Fact]
    public void AlignCenter_WritesSeparatorOnSerialize()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.AlignCenter, 0, 0)!;
        var text = DocumentTableOperations.Serialize(
            new DocumentTable(string.Empty, mutation.Rows, mutation.ColumnStyles));
        Assert.Contains(":---:", text);
    }

    [Fact]
    public void CellClear_EmptiesTargetCell()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.CellClear, 1, 2)!;
        Assert.Equal(string.Empty, mutation.Rows[1][2]);
        Assert.Equal(string.Empty, mutation.Plain![1][2]);
        Assert.Null(mutation.Raw);
        var reparsed = Roundtrip(table, mutation);
        Assert.Equal(string.Empty, reparsed.Rows[1][2]);
        Assert.Equal(new[] { "left", "center", "right" }, Alignments(reparsed));
    }

    [Fact]
    public void ToParagraph_JoinsRowCells()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.ToParagraph, 0, 0)!;
        Assert.Equal("A B\n1 2\n3 4", mutation.Raw);
        Assert.DoesNotContain("|", mutation.Raw);
    }

    [Fact]
    public void TableCopy_ReturnsMarkdownReparseableToSameTable()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.TableCopy, 0, 0)!;
        Assert.NotNull(mutation.Raw);
        var reparsed = DocumentTable.TryParse(mutation.Raw!)!;
        Assert.Equal(table.Rows, reparsed.Rows);
        Assert.Equal(Alignments(table), Alignments(reparsed));
    }

    [Fact]
    public void TableFormat_ReturnsMarkdownReparseableToSameTable()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.TableFormat, 0, 0)!;
        Assert.NotNull(mutation.Raw);
        var reparsed = DocumentTable.TryParse(mutation.Raw!)!;
        Assert.Equal(table.Rows, reparsed.Rows);
        Assert.Equal(Alignments(table), Alignments(reparsed));
    }

    [Fact]
    public void TableDelete_ReturnsEmptyRaw()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.TableDelete, 0, 0)!;
        Assert.Equal(string.Empty, mutation.Raw);
    }

    [Fact]
    public void TableCsv_MatchesToCsv()
    {
        var table = Sample();
        var mutation = DocumentTableOperations.Apply(table, TableAction.TableCsv, 0, 0)!;
        Assert.Equal(table.ToCsv(), mutation.Raw);
    }

    [Fact]
    public void TableInsert_ReturnsDefaultThreeByThreeTable()
    {
        var mutation = DocumentTableOperations.Apply(Sample(), TableAction.TableInsert, 0, 0)!;
        Assert.NotNull(mutation.Raw);
        var reparsed = DocumentTable.TryParse(mutation.Raw!)!;
        Assert.Equal(3, reparsed.Rows[0].Length);
        Assert.Equal(4, reparsed.Rows.Length);
        Assert.All(reparsed.Rows.SelectMany(row => row), cell => Assert.Equal(string.Empty, cell));
    }

    [Fact]
    public void StructuralMutations_KeepRawNull()
    {
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.RowAbove, 1, 0)!.Raw);
        Assert.Null(DocumentTableOperations.Apply(Sample(), TableAction.ColDelete, 0, 0)!.Raw);
    }

    [Fact]
    public void Alignment_FollowsColumnSwap()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.ColRight, 0, 0)!;
        Assert.Equal(new[] { "2", "1", "3" }, mutation.Rows[1]);
        var reparsed = Roundtrip(table, mutation);
        Assert.Equal(new[] { "center", "left", "right" }, Alignments(reparsed));
    }

    [Fact]
    public void Alignment_FollowsColumnInsert()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.ColBefore, 0, 1)!;
        var reparsed = Roundtrip(table, mutation);
        Assert.Equal(new[] { "left", "", "center", "right" }, Alignments(reparsed));
        Assert.Equal(new[] { "1", "", "2", "3" }, mutation.Rows[1]);
    }

    [Fact]
    public void Alignment_FollowsColumnDelete()
    {
        var table = Aligned();
        var mutation = DocumentTableOperations.Apply(table, TableAction.ColDelete, 0, 1)!;
        Assert.Equal(new[] { "1", "3" }, mutation.Rows[1]);
        var reparsed = Roundtrip(table, mutation);
        Assert.Equal(new[] { "left", "right" }, Alignments(reparsed));
    }

    [Fact]
    public void Plain_FlowsThroughColumnSwap()
    {
        var table = Rich();
        var swapped = DocumentTableOperations.Apply(table, TableAction.ColRight, 1, 0)!;
        Assert.Equal("`a|b`", swapped.Rows[1][0]);
        Assert.Equal("**b**", swapped.Rows[1][1]);
        Assert.Equal("a|b", swapped.Plain![1][0]);
        Assert.Equal("b", swapped.Plain[1][1]);
    }

    [Fact]
    public void RichCells_SurviveRowInsertRoundtrip()
    {
        var table = Rich();
        var mutation = DocumentTableOperations.Apply(table, TableAction.RowAbove, 1, 0)!;
        var reparsed = Roundtrip(table, mutation);
        Assert.Equal(3, reparsed.Rows.Length);
        Assert.Equal("**b**", reparsed.Rows[2][0]);
        Assert.Equal("`a|b`", reparsed.Rows[2][1]);
        Assert.Equal("center", Alignments(reparsed)[1]);
    }

    [Fact]
    public void LegacyTableWithoutPlain_MutatesWithoutPlain()
    {
        var legacy = new DocumentTable("| A | B |\n| --- | --- |\n| 1 | 2 |",
            [["A", "B"], ["1", "2"]], ["", ""]);
        var mutation = DocumentTableOperations.Apply(legacy, TableAction.RowAbove, 1, 0)!;
        Assert.Null(mutation.Plain);
        Assert.Equal(3, mutation.Rows.Length);
    }
}
