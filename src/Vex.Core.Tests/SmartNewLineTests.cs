using Vex.Core.Editor;
using Xunit;

namespace Vex.Core.Tests;

public sealed class SmartNewLineTests
{
    [Fact]
    public void PlainText_InsertsPlainNewline()
    {
        var change = SmartNewLine.CreateChange("正文一行", 4, 0);
        Assert.Equal(4, change.Start);
        Assert.Equal(0, change.Length);
        Assert.Equal("\n", change.Text);
    }

    [Fact]
    public void UnorderedListDash_ContinuesDashAtCaret()
    {
        const string text = "- 甲";
        var change = SmartNewLine.CreateChange(text, text.Length, 0);
        Assert.Equal(text.Length, change.Start);
        Assert.Equal(0, change.Length);
        Assert.Equal("\n- ", change.Text);
    }

    [Fact]
    public void UnorderedListStar_ContinuesStar()
    {
        var change = SmartNewLine.CreateChange("* 甲", 4, 0);
        Assert.Equal("\n* ", change.Text);
    }

    [Fact]
    public void OrderedList_IncrementsNumber()
    {
        var change = SmartNewLine.CreateChange("3. 甲", 4, 0);
        Assert.Equal("\n4. ", change.Text);
    }

    [Fact]
    public void OrderedListParen_KeepsParen()
    {
        var change = SmartNewLine.CreateChange("2) 甲", 4, 0);
        Assert.Equal("\n3) ", change.Text);
    }

    [Fact]
    public void TaskList_ResetsCheckboxToEmpty()
    {
        var change = SmartNewLine.CreateChange("- [x] 已完成", 8, 0);
        Assert.Equal("\n- [ ] ", change.Text);
    }

    [Fact]
    public void Quote_ContinuesQuote()
    {
        var change = SmartNewLine.CreateChange("> 引用", 4, 0);
        Assert.Equal("\n> ", change.Text);
    }

    [Fact]
    public void QuoteWithList_ContinuesBoth()
    {
        var change = SmartNewLine.CreateChange("> - 甲", 5, 0);
        Assert.Equal("\n> - ", change.Text);
    }

    [Fact]
    public void EmptyListLine_ExitsList()
    {
        var change = SmartNewLine.CreateChange("- ", 2, 0);
        Assert.Equal(0, change.Start);
        Assert.Equal(2, change.Length);
        Assert.Equal("\n", change.Text);
    }

    [Fact]
    public void EmptyTaskLine_ExitsTask()
    {
        var change = SmartNewLine.CreateChange("- [ ] ", 6, 0);
        Assert.Equal(0, change.Start);
        Assert.Equal(6, change.Length);
        Assert.Equal("\n", change.Text);
    }

    [Fact]
    public void EmptyQuoteLine_ExitsQuote()
    {
        var change = SmartNewLine.CreateChange("> ", 2, 0);
        Assert.Equal("\n", change.Text);
    }

    [Fact]
    public void MidLineText_SplitsLineAndContinuesList()
    {
        var text = "- 甲乙";
        var change = SmartNewLine.CreateChange(text, 4, 0);
        Assert.Contains("- ", change.Text);
    }

    [Fact]
    public void Selection_OnListLine_ExitsList()
    {
        var change = SmartNewLine.CreateChange("- 甲乙", 2, 2);
        Assert.Equal(0, change.Start);
        Assert.Equal(4, change.Length);
        Assert.Equal("\n", change.Text);
    }

    [Fact]
    public void IndentedList_PreservesIndent()
    {
        var change = SmartNewLine.CreateChange("  - 甲", 5, 0);
        Assert.Equal("\n  - ", change.Text);
    }
}
