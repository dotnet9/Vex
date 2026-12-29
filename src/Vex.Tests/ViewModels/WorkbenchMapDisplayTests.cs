using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchMapDisplayTests : IDisposable
{
    private readonly string _root;

    public WorkbenchMapDisplayTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-mapdisplay-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel(string markdown)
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
        vm.SetMarkdown(markdown);
        return vm;
    }

    private const string Sample = "# 计划\n\n开篇段落。\n\n## 背景\n\n- 要点一\n";

    [Fact]
    public void SetMapDisplay_ClampsLengthAndBumpsVersion()
    {
        var vm = CreateViewModel(Sample);
        var before = vm.MapSettingsVersion;
        vm.SetMapDisplay(500, null, null, null);
        Assert.Equal(120, vm.MapSummaryLength);
        vm.SetMapDisplay(0, null, null, null);
        Assert.Equal(1, vm.MapSummaryLength);
        vm.SetMapDisplay(null, false, null, null);
        Assert.False(vm.MapShowParagraphs);
        Assert.True(vm.MapSettingsVersion > before);
    }

    [Fact]
    public void SetMapDisplay_SameValuesDoNotBumpVersion()
    {
        var vm = CreateViewModel(Sample);
        var before = vm.MapSettingsVersion;
        vm.SetMapDisplay(30, true, true, false);
        Assert.Equal(before, vm.MapSettingsVersion);
    }

    [Fact]
    public void MapContent_FirstLineAndTableRetainSeparateSourceRanges()
    {
        const string table = "| A | B |\n| --- | --- |\n| x | y |";
        const string source = "首行正文\n\n" + table + "\n\n尾段";
        var vm = CreateViewModel(source);
        vm.SetMapDisplay(2, true, true, true);
        var nodes = vm.BuildChapterMap().Nodes;
        vm.SelectMapContent(nodes.First(node => node.Kind == "paragraph"));
        Assert.Equal(0, vm.SelectedMapContent?.Start);
        Assert.Equal("首行正文", vm.SelectedMapContent?.Text);
        vm.SelectMapContent(nodes.Single(node => node.Kind == "table"));
        var selected = Assert.IsType<WorkbenchViewModel.MapContentSelection>(vm.SelectedMapContent);
        Assert.Equal(table, selected.Text);
        Assert.Equal(table, source.Substring(selected.Start, selected.Length));
        Assert.Equal(-1, vm.SelectedChapterStart);
    }

    [Fact]
    public void MapContent_LocatesTheSecondRepeatedParagraphWithOriginalLineEndings()
    {
        const string paragraph = "相同开头的段落\r\n跨行文字";
        const string source = "# 章节\r\n\r\n" + paragraph + "\r\n\r\n" + paragraph;
        var vm = CreateViewModel(source);
        vm.SetMapDisplay(3, true, true, false);
        var nodes = vm.BuildChapterMap().Nodes.Where(node => node.Kind == "paragraph").ToArray();
        Assert.Equal(2, nodes.Length);
        Assert.Equal(nodes[0].Title, nodes[1].Title);
        vm.SelectMapContent(nodes[1]);
        var detail = Assert.IsType<WorkbenchViewModel.MapContentSelection>(vm.SelectedMapContent);
        Assert.Equal((6, 7), (detail.Line, detail.EndLine));
        Assert.Equal(source.LastIndexOf(paragraph, StringComparison.Ordinal), detail.Start);
        Assert.Equal(paragraph, source.Substring(detail.Start, detail.Length));
        Assert.Contains("跨行文字", detail.Text);
        Assert.Equal(source, vm.Markdown);
        vm.SelectChapter(0);
        Assert.Null(vm.SelectedMapContent);
        vm.SelectMapContent(nodes[0]);
        vm.SetMarkdown("# 新文档");
        Assert.Null(vm.SelectedMapContent);
    }

    [Fact]
    public void BuildChapterMap_IncludesContentSummaries()
    {
        var vm = CreateViewModel(Sample);
        var tree = vm.BuildChapterMap();
        var background = tree.Root.Children.Single(item => item.IsHeading);
        Assert.Contains(background.Children, item => item.Kind == "list");
        Assert.Equal("要点一", background.Children.First(item => item.Kind == "list").Title);

        vm.SetMapDisplay(2, null, null, null);
        var clipped = vm.BuildChapterMap();
        var clippedBackground = clipped.Root.Children.Single(item => item.IsHeading);
        Assert.Equal("要点…", clippedBackground.Children.First(item => item.Kind == "list").Title);
    }

    [Fact]
    public void BuildChapterMap_HidesBlocksWhenDisabled()
    {
        var vm = CreateViewModel(Sample);
        vm.SetMapDisplay(null, null, null, false);
        vm.SetMapDisplay(null, false, false, null);
        var tree = vm.BuildChapterMap();
        Assert.Single(tree.Root.Children);
        Assert.True(tree.Root.Children[0].IsHeading);
        Assert.Empty(tree.Root.Children[0].Children);
    }

    [Fact]
    public void CollapseAndExpand_ControlVisibleChildren()
    {
        var vm = CreateViewModel(Sample);
        var background = vm.BuildChapterMap().Root.Children.Single(item => item.IsHeading);
        Assert.False(vm.IsMapCollapsed(background.Start));
        vm.ToggleMapCollapsed(background.Start);
        Assert.True(vm.IsMapCollapsed(background.Start));
        Assert.Empty(vm.BuildChapterMap().Root.Children.Single(item => item.IsHeading).Children);
        vm.ToggleMapCollapsed(background.Start);
        Assert.Single(vm.BuildChapterMap().Root.Children.Single(item => item.IsHeading).Children);
    }

    [Fact]
    public void CollapseMapAll_CollapsesHeadingBranchesAndExpandRestores()
    {
        var vm = CreateViewModel(Sample);
        vm.CollapseMapAll();
        Assert.True(vm.MapCollapsedCount > 0);
        Assert.True(vm.BuildChapterMap().Root.Children.Single(item => item.IsHeading).Children.Count == 0);
        vm.ExpandMapAll();
        Assert.Equal(0, vm.MapCollapsedCount);
        Assert.Single(vm.BuildChapterMap().Root.Children.Single(item => item.IsHeading).Children);
    }

    [Fact]
    public void SummaryInput_KeepsLastValidLengthAndIgnoresInvalidEdits()
    {
        var vm = CreateViewModel(Sample);
        vm.ApplyMapSummaryInput("1");
        Assert.Equal(1, vm.MapSummaryLength);
        vm.ApplyMapSummaryInput("43");
        var version = vm.MapSettingsVersion;
        foreach (var input in new[] { "", "0", "-1", "121", "30.5", "abc", "999999999999" })
        {
            vm.ApplyMapSummaryInput(input);
            Assert.Equal(43, vm.MapSummaryLength);
            Assert.Equal(version, vm.MapSettingsVersion);
        }
        vm.ApplyMapSummaryInput("120");
        Assert.Equal(120, vm.MapSummaryLength);
    }

    [Fact]
    public void HeadingsOnly_RestoresCustomVisibilityAndTracksManualChanges()
    {
        var vm = CreateViewModel(Sample);
        vm.SetMapDisplay(46, false, true, true);
        vm.ToggleMapHeadingsOnly();
        Assert.True(vm.MapHeadingsOnly);
        vm.ToggleMapHeadingsOnly();
        Assert.Equal((false, true, true), (vm.MapShowParagraphs, vm.MapShowLists, vm.MapShowBlocks));
        vm.SetMapDisplay(null, false, false, false);
        Assert.True(vm.MapHeadingsOnly);
        vm.SetMapDisplay(null, true, null, null);
        Assert.False(vm.MapHeadingsOnly);
        Assert.Equal(46, vm.MapSummaryLength);
    }

    [Fact]
    public void ToggleMapHeadingsOnly_FlipsVisibilityFlags()
    {
        var vm = CreateViewModel(Sample);
        vm.ToggleMapHeadingsOnly();
        Assert.True(vm.MapHeadingsOnly);
        Assert.False(vm.MapShowParagraphs);
        Assert.False(vm.MapShowLists);
        Assert.False(vm.MapShowBlocks);
        vm.ToggleMapHeadingsOnly();
        Assert.False(vm.MapHeadingsOnly);
        Assert.True(vm.MapShowParagraphs);
        Assert.True(vm.MapShowLists);
    }

    [Fact]
    public void ToggleMapSource_SwapsLayoutAndBack()
    {
        var vm = CreateViewModel(Sample);
        vm.SetLayout("three");
        vm.ToggleMapSource();
        Assert.Equal("source-map", vm.Layout);
        vm.ToggleMapSource();
        Assert.Equal("three", vm.Layout);
    }

    [Fact]
    public void FocusAndTypewriterModes_ToggleAndPersist()
    {
        var vm = CreateViewModel(Sample);
        Assert.False(vm.IsFocusMode);
        Assert.False(vm.IsTypewriterMode);
        vm.ToggleFocusMode();
        vm.ToggleTypewriterMode();
        Assert.True(vm.IsFocusMode);
        Assert.True(vm.IsTypewriterMode);
        var version = vm.FocusVersion;
        vm.ToggleFocusMode();
        Assert.False(vm.IsFocusMode);
        Assert.True(vm.FocusVersion > version);
    }

    [Fact]
    public void SetMapStyle_UpdatesOnlyOnKnownStyles()
    {
        var vm = CreateViewModel(Sample);
        var before = vm.MapSettingsVersion;
        vm.SetMapStyle("mono");
        Assert.Equal("mono", vm.MapStyle);
        Assert.True(vm.MapSettingsVersion > before);
        vm.SetMapStyle("mono");
        var stable = vm.MapSettingsVersion;
        vm.SetMapStyle("spiral");
        Assert.Equal("mono", vm.MapStyle);
        Assert.Equal(stable, vm.MapSettingsVersion);
    }
}
