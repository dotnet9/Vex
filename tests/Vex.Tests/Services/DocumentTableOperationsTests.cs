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
}
