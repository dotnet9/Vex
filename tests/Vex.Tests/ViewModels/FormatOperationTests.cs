using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class FormatOperationTests : IDisposable
{
    private readonly string _root;

    public FormatOperationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-format-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private WorkbenchViewModel CreateLoaded(string markdown)
    {
        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.NewDocument();
        vm.SetMarkdown(markdown);
        return vm;
    }

    [Fact]
    public void WrapSelection_WrapsPlainSelection()
    {
        var vm = CreateLoaded("前缀ABC后缀");
        var start = vm.Markdown.IndexOf("ABC", StringComparison.Ordinal);

        vm.WrapSelection(start, 3, "**");

        Assert.Equal("前缀**ABC**后缀", vm.Markdown);
    }

    [Fact]
    public void WrapSelection_UnwrapsAlreadyWrapped()
    {
        var vm = CreateLoaded("**ABC**");
        var start = vm.Markdown.IndexOf("**", StringComparison.Ordinal);

        vm.WrapSelection(start, 7, "**");

        Assert.Equal("ABC", vm.Markdown);
    }

    [Fact]
    public void WrapSelection_OutOfRangeIsNoOp()
    {
        var vm = CreateLoaded("正文");
        vm.WrapSelection(999, 1, "**");
        Assert.Equal("正文", vm.Markdown);
    }

    [Fact]
    public void ToggleHeading_ConvertsPlainLineToHeading()
    {
        var vm = CreateLoaded("标题行\n");
        var start = vm.Markdown.IndexOf("标题行", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 2);

        Assert.Equal("## 标题行\n", vm.Markdown);
    }

    [Fact]
    public void ToggleHeading_NormalizesExistingLevel()
    {
        var vm = CreateLoaded("### 深标题\n");
        var start = vm.Markdown.IndexOf("深标题", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 1);

        Assert.Equal("# 深标题\n", vm.Markdown);
    }

    [Fact]
    public void ToggleHeading_LevelZeroStripsHeadingPrefix()
    {
        var vm = CreateLoaded("## 标题行\n");
        var start = vm.Markdown.IndexOf("标题行", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 0);

        Assert.Equal("标题行\n", vm.Markdown);
    }

    [Fact]
    public void ToggleHeading_LevelZeroKeepsPlainLine()
    {
        var vm = CreateLoaded("正文行\n");
        var start = vm.Markdown.IndexOf("正文行", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 0);

        Assert.Equal("正文行\n", vm.Markdown);
    }

    [Fact]
    public void ToggleQuote_TogglesQuotePrefix()
    {
        var vm = CreateLoaded("普通行\n");
        var start = vm.Markdown.IndexOf("普通行", StringComparison.Ordinal);
        vm.ToggleQuote(start);
        Assert.Equal("> 普通行\n", vm.Markdown);

        vm.ToggleQuote(vm.Markdown.IndexOf("普通行", StringComparison.Ordinal));
        Assert.Equal("普通行\n", vm.Markdown);
    }

    [Fact]
    public void ToggleHeading_KeepsSurroundingLines()
    {
        var vm = CreateLoaded("前言\n\n目标行\n\n后记\n");
        var start = vm.Markdown.IndexOf("目标行", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 2);

        Assert.Equal("前言\n\n## 目标行\n\n后记\n", vm.Markdown);
    }

    [Fact]
    public void ToggleUnorderedList_TogglesPrefix()
    {
        var vm = CreateLoaded("待办项\n");
        var start = vm.Markdown.IndexOf("待办项", StringComparison.Ordinal);

        vm.ToggleUnorderedList(start);
        Assert.Equal("- 待办项\n", vm.Markdown);

        vm.ToggleUnorderedList(vm.Markdown.IndexOf("待办项", StringComparison.Ordinal));
        Assert.Equal("待办项\n", vm.Markdown);
    }

    [Fact]
    public void ToggleOrderedList_TogglesPrefix()
    {
        var vm = CreateLoaded("第一步\n");
        var start = vm.Markdown.IndexOf("第一步", StringComparison.Ordinal);

        vm.ToggleOrderedList(start);
        Assert.Equal("1. 第一步\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTaskList_TogglesPrefix()
    {
        var vm = CreateLoaded("任务项\n");
        var start = vm.Markdown.IndexOf("任务项", StringComparison.Ordinal);

        vm.ToggleTaskList(start);
        Assert.Equal("- [ ] 任务项\n", vm.Markdown);

        vm.ToggleTaskList(vm.Markdown.IndexOf("任务项", StringComparison.Ordinal));
        Assert.Equal("任务项\n", vm.Markdown);
    }

    [Fact]
    public void ToggleList_KeepsSurroundingLines()
    {
        var vm = CreateLoaded("前文\n\n条目甲\n条目乙\n");
        var start = vm.Markdown.IndexOf("条目甲", StringComparison.Ordinal);

        vm.ToggleUnorderedList(start);

        Assert.Equal("前文\n\n- 条目甲\n条目乙\n", vm.Markdown);
    }

    [Fact]
    public void InsertAt_PutsSnippetAtOffset()
    {
        var vm = CreateLoaded("前后");

        vm.InsertAt(2, "[链接](https://example.com)");

        Assert.Equal("前后[链接](https://example.com)", vm.Markdown);
    }

    [Fact]
    public void InsertAt_OutOfRangeIsNoOp()
    {
        var vm = CreateLoaded("正文");

        vm.InsertAt(99, "片段");

        Assert.Equal("正文", vm.Markdown);
    }

    [Fact]
    public void InsertAt_ThenUndo_RestoresText()
    {
        var vm = CreateLoaded("正文");

        vm.InsertAt(2, "补充");
        Assert.Equal("正文补充", vm.Markdown);

        vm.Undo();
        Assert.Equal("正文", vm.Markdown);
    }

    [Fact]
    public void UndoRedo_RevertsAndReappliesFormatOperation()
    {
        var vm = CreateLoaded("标题行\n");
        var start = vm.Markdown.IndexOf("标题行", StringComparison.Ordinal);

        vm.ToggleHeading(start, 3, 2);
        Assert.Equal("## 标题行\n", vm.Markdown);
        Assert.True(vm.CanUndo);

        vm.Undo();
        Assert.Equal("标题行\n", vm.Markdown);
        Assert.True(vm.CanRedo);

        vm.Redo();
        Assert.Equal("## 标题行\n", vm.Markdown);

        vm.Undo();
        Assert.Equal("标题行\n", vm.Markdown);
    }
}
