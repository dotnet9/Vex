using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class SourceContextMenuTests : IDisposable
{
    private const string Document =
        "# Title\n\nSome plain paragraph text here.\n\n| Alpha | Beta | Gamma |\n| --- | --- | --- |\n| 1 | 2 | 3 |\n| 4 | 5 | 6 |\n\nAnother paragraph below the table.\n";

    private readonly string _root;
    private readonly CaretProbe _caret = new();
    private readonly WorkbenchViewModel _vm;

    public SourceContextMenuTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-source-menu-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        _vm.NewDocument();
        _vm.SetMarkdown(Document);
        EventBus.Default.Subscribe(_caret);
    }

    public void Dispose()
    {
        EventBus.Default.Unsubscribe(_caret);
        TestDirectory.Delete(_root);
    }

    private int OffsetOf(string needle) => Document.IndexOf(needle, StringComparison.Ordinal);

    private int OffsetInDocument(string needle) => _vm.Markdown.IndexOf(needle, StringComparison.Ordinal);

    private List<string[]> ParsedRows()
    {
        var hit = MarkdownElementOperations.FindTableAt(_vm.Markdown, OffsetInDocument("| Alpha"));
        Assert.NotNull(hit);
        var parsed = MarkdownElementOperations.ParseTable(hit!.Raw);
        Assert.NotNull(parsed);
        return [.. parsed!.Rows];
    }

    private string[] ParsedAligns()
    {
        var hit = MarkdownElementOperations.FindTableAt(_vm.Markdown, OffsetInDocument("| Alpha"));
        Assert.NotNull(hit);
        var parsed = MarkdownElementOperations.ParseTable(hit!.Raw);
        Assert.NotNull(parsed);
        return parsed!.Align;
    }

    [Fact]
    public void InTableAtCaret_FollowsCaretPlacement()
    {
        _caret.Offset = OffsetOf("Alpha");
        Assert.True(_vm.InTableAtCaret());

        _caret.Offset = OffsetOf("Some plain");
        Assert.False(_vm.InTableAtCaret());
    }

    [Fact]
    public void ApplyTableAction_RowAbove_InsertsEmptyRowBeforeCurrent()
    {
        _caret.Offset = OffsetOf("| 1 |");

        Assert.True(_vm.ApplyTableAction(MarkdownTableAction.RowAbove));

        var parsed = ParsedRows();
        Assert.Equal(4, parsed.Count);
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, parsed[0]);
        Assert.Equal(new[] { "", "", "" }, parsed[1]);
        Assert.Equal(new[] { "1", "2", "3" }, parsed[2]);
        Assert.Equal(new[] { "4", "5", "6" }, parsed[3]);
    }

    [Fact]
    public void ApplyTableAction_RowBelow_AppendsRowAfterCurrent()
    {
        _caret.Offset = OffsetOf("| 4 |");

        Assert.True(_vm.ApplyTableAction(MarkdownTableAction.RowBelow));

        var parsed = ParsedRows();
        Assert.Equal(4, parsed.Count);
        Assert.Equal(new[] { "", "", "" }, parsed[^1]);
        Assert.Equal(new[] { "4", "5", "6" }, parsed[^2]);
    }

    [Fact]
    public void ApplyTableAction_ColRight_SwapsWithNextColumn()
    {
        _caret.Offset = OffsetOf("Alpha");

        Assert.True(_vm.ApplyTableAction(MarkdownTableAction.ColRight));

        var parsed = ParsedRows();
        Assert.Equal(new[] { "Beta", "Alpha", "Gamma" }, parsed[0]);
        Assert.Equal(new[] { "2", "1", "3" }, parsed[1]);
        Assert.Equal(new[] { "5", "4", "6" }, parsed[2]);
    }

    [Fact]
    public void ApplyTableAction_AlignCenter_UpdatesSeparator()
    {
        _caret.Offset = OffsetOf("Gamma");

        Assert.True(_vm.ApplyTableAction(MarkdownTableAction.AlignCenter));

        Assert.Equal(new[] { "", "", "center" }, ParsedAligns());
    }

    [Fact]
    public void ApplyTableAction_OutsideTable_ReturnsFalseAndKeepsDocument()
    {
        _caret.Offset = OffsetOf("Some plain");

        Assert.False(_vm.ApplyTableAction(MarkdownTableAction.RowAbove));
        Assert.Equal(Document, _vm.Markdown);
    }

    [Fact]
    public void ApplyTableAction_ThenUndo_RestoresTable()
    {
        _caret.Offset = OffsetOf("| 1 |");
        _vm.ApplyTableAction(MarkdownTableAction.RowDelete);

        _vm.Undo();

        Assert.Equal(Document, _vm.Markdown);
    }

    [Fact]
    public void ConvertBlockAtCaret_HeadingKind_ReplacesBlockLine()
    {
        _caret.Offset = OffsetOf("Some plain");

        Assert.True(_vm.ConvertBlockAtCaret("heading2"));

        Assert.Contains("## Some plain paragraph text here.", _vm.Markdown);
    }

    [Fact]
    public void ConvertBlockAtCaret_TaskKind_PrefixesLine()
    {
        _caret.Offset = OffsetOf("Another paragraph");

        Assert.True(_vm.ConvertBlockAtCaret("task"));

        Assert.Contains("- [ ] Another paragraph below the table.", _vm.Markdown);
    }

    [Fact]
    public void ConvertBlockAtCaret_ParagraphOnPlainBlock_IsNoChange()
    {
        _caret.Offset = OffsetOf("Some plain");

        Assert.False(_vm.ConvertBlockAtCaret("paragraph"));
        Assert.Equal(Document, _vm.Markdown);
    }

    [Fact]
    public void BlockTextAtCaret_ReturnsWholeBlock()
    {
        _caret.Offset = OffsetOf("plain paragraph");

        Assert.Equal("Some plain paragraph text here.", _vm.BlockTextAtCaret());
    }

    [Fact]
    public void DeleteBlockAtCaret_RemovesBlockAndTrailingNewline()
    {
        _caret.Offset = OffsetOf("plain paragraph");

        Assert.True(_vm.DeleteBlockAtCaret());

        Assert.DoesNotContain("Some plain paragraph text here.", _vm.Markdown);
        Assert.Contains("\n\n| Alpha |", _vm.Markdown);
    }

    [Fact]
    public void InsertParagraphAbove_AddsBlankLineBeforeCurrent()
    {
        _caret.Offset = OffsetOf("Another paragraph");

        _vm.InsertParagraphAbove();

        Assert.Contains("\n\n\nAnother paragraph", _vm.Markdown);
    }

    [Fact]
    public void InsertParagraphBelow_AddsBlankLineAfterCurrent()
    {
        _caret.Offset = OffsetOf("Some plain");

        _vm.InsertParagraphBelow();

        Assert.Contains("Some plain paragraph text here.\n\n\n| Alpha |", _vm.Markdown);
    }

    [Fact]
    public void InsertStarterTable_InsertsThreeColumnSkeleton()
    {
        _caret.Offset = OffsetOf("Some plain");

        _vm.InsertStarterTable();

        Assert.Contains("\n|  ", _vm.Markdown);
        Assert.Contains("\n| --- | --- | --- |\n|  |  |  |\n", _vm.Markdown);
    }

    [Fact]
    public void DeleteRange_RemovesExactSpan()
    {
        _caret.Offset = 0;
        var start = OffsetOf("plain ");

        _vm.DeleteRange(start, "plain ".Length);

        Assert.Equal(Document.Replace("plain ", string.Empty), _vm.Markdown);
    }

    [Fact]
    public void DeleteRange_OutOfRangeIsNoOp()
    {
        _vm.DeleteRange(Document.Length - 1, 5);

        Assert.Equal(Document, _vm.Markdown);
    }

    [Fact]
    public void ApplyBlockTableAction_RowDown_SwapsFirstTwoDataRows()
    {
        const string table = "| Alpha | Beta |\n| --- | --- |\n| 1 | 2 |\n| 3 | 4 |";
        _vm.SetMarkdown("Before\n\n" + table + "\n\nAfter");
        var start = _vm.Markdown.IndexOf("| Alpha", StringComparison.Ordinal);
        var block = new InstantBlock(0, start, start + table.Length, "table", table, string.Empty, 0);

        Assert.True(_vm.ApplyBlockTableAction(block, MarkdownTableAction.RowDown));

        var parsed = ParsedRows();
        Assert.Equal(new[] { "3", "4" }, parsed[1]);
        Assert.Equal(new[] { "1", "2" }, parsed[2]);
    }

    [Fact]
    public void ApplyBlockTableAction_AlignRight_SetsFirstColumnAlign()
    {
        const string table = "| Alpha | Beta |\n| --- | --- |\n| 1 | 2 |";
        _vm.SetMarkdown(table);
        var start = _vm.Markdown.IndexOf("| Alpha", StringComparison.Ordinal);
        var block = new InstantBlock(0, start, start + table.Length, "table", table, string.Empty, 0);

        Assert.True(_vm.ApplyBlockTableAction(block, MarkdownTableAction.AlignRight));

        Assert.Equal(new[] { "right", "" }, ParsedAligns());
    }

    [Fact]
    public void ApplyBlockTableAction_StaleBlockRaw_ReturnsFalse()
    {
        const string table = "| Alpha | Beta |\n| --- | --- |\n| 1 | 2 |";
        _vm.SetMarkdown(table);
        var block = new InstantBlock(0, 0, table.Length, "table", "| Old | Table |\n| --- | --- |\n| x | y |", string.Empty, 0);

        Assert.False(_vm.ApplyBlockTableAction(block, MarkdownTableAction.RowDown));
        Assert.Equal(table, _vm.Markdown);
    }

    [Fact]
    public void UpdateOutlineFollow_SelectsNearestHeadingAboveOffset()
    {
        const string document = "# Alpha\n\ntext\n\n## Beta\n\nmore\n\n### Gamma\n\ntail\n";
        _vm.SetMarkdown(document);

        var beta = document.IndexOf("## Beta", StringComparison.Ordinal);
        _vm.UpdateOutlineFollow(beta + 2);
        Assert.All(_vm.OutlineRows.Where(row => row.Selected), row => Assert.Equal("Beta", row.Item.Title));

        var gamma = document.IndexOf("### Gamma", StringComparison.Ordinal);
        _vm.UpdateOutlineFollow(gamma + 2);
        Assert.All(_vm.OutlineRows.Where(row => row.Selected), row => Assert.Equal("Gamma", row.Item.Title));

        _vm.UpdateOutlineFollow(0);
        Assert.All(_vm.OutlineRows.Where(row => row.Selected), row => Assert.Equal("Alpha", row.Item.Title));
    }

    [Fact]
    public void UpdateOutlineFollow_SameHeadingRepeat_DoesNotReset()
    {
        const string document = "# Alpha\n\nbody\n";
        _vm.SetMarkdown(document);
        _vm.UpdateOutlineFollow(document.IndexOf("body", StringComparison.Ordinal));
        var rows = _vm.OutlineRows;

        _vm.UpdateOutlineFollow(document.IndexOf("body", StringComparison.Ordinal) + 1);

        Assert.Equal(rows, _vm.OutlineRows);
    }

    private sealed class CaretProbe
    {
        public int Offset;
        [EventHandler]
        public void Handle(EditorSelectionQuery query) =>
            query.Result = new EditorSelectionInfo(string.Empty, Offset, 0);
    }
}
