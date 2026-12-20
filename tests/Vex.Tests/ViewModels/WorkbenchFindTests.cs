using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchFindTests : IDisposable
{
    private readonly string _root;
    private WorkbenchViewModel? _vm;

    public WorkbenchFindTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-find-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        _vm?.StopWatching();
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return _vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    [Fact]
    public void RegexReplacementUsesTheSameCapturesForSingleAndAll()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "cat1 cat2 cat3";
        vm.OpenFind(true);
        vm.SetFindOption(null, null, true);
        vm.UpdateFindQuery("cat([0-9])");
        vm.StepFind(false);
        vm.ReplaceCurrent("dog$1");
        Assert.Equal("cat1 dog2 cat3", vm.Markdown);
        Assert.Equal(10, vm.CurrentMatch!.Start);
        Assert.Equal(2, vm.ReplaceAllMatches("dog$1"));
        Assert.Equal("dog1 dog2 dog3", vm.Markdown);
        vm.Undo();
        Assert.Equal(2, vm.FindMatches.Count);
        vm.UpdateFindQuery("[");
        Assert.NotNull(vm.FindError);
        Assert.Empty(vm.FindMatches);
        Assert.Equal(0, vm.ReplaceAllMatches("bad"));
        Assert.Equal("cat1 dog2 cat3", vm.Markdown);
    }

    [Fact]
    public void ReadModeAllowsFindingButDoesNotModifyTheDocument()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "test test";
        vm.SetLayout("read");
        vm.OpenFind(true);
        vm.UpdateFindQuery("test");
        Assert.Equal(2, vm.FindMatches.Count);
        vm.ReplaceCurrent("bad");
        Assert.Equal(0, vm.ReplaceAllMatches("bad"));
        Assert.Equal("test test", vm.Markdown);
    }

    [Fact]
    public void UpdateFindQuery_ComputesMatchesAndCurrent()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "Alpha beta Alpha x Alpha";

        vm.UpdateFindQuery("alpha");

        Assert.Equal(3, vm.FindMatches.Count);
        Assert.Equal(0, vm.FindCurrent);
        Assert.NotNull(vm.CurrentMatch);
    }

    [Fact]
    public void FindNext_CyclesThroughMatches()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "甲 乙 甲 乙 甲";
        vm.UpdateFindQuery("甲");

        vm.FindNext(-1);
        Assert.Equal(0, vm.FindCurrent);
        vm.FindNext(vm.CurrentMatch!.Start + vm.CurrentMatch.Length);
        Assert.Equal(1, vm.FindCurrent);
        vm.FindNext(vm.CurrentMatch!.Start + vm.CurrentMatch.Length);
        Assert.Equal(2, vm.FindCurrent);
        vm.FindNext(vm.CurrentMatch!.Start + vm.CurrentMatch.Length);
        Assert.Equal(0, vm.FindCurrent);
    }

    [Fact]
    public void FindPrevious_WrapsBackward()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "甲 乙 甲";
        vm.UpdateFindQuery("甲");

        vm.FindPrevious(int.MaxValue);
        Assert.Equal(1, vm.FindCurrent);
    }

    [Fact]
    public void ReplaceCurrent_ReplacesOnlyCurrentMatch()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "甲乙甲";
        vm.UpdateFindQuery("甲");

        vm.FindNext(-1);
        vm.ReplaceCurrent("丙");

        Assert.Equal("丙乙甲", vm.Markdown);
        Assert.Equal(1, vm.FindMatches.Count);
    }

    [Fact]
    public void ReplaceAllMatches_ReplacesEveryMatch()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "甲乙甲";
        vm.UpdateFindQuery("甲");

        var count = vm.ReplaceAllMatches("丙");

        Assert.Equal(2, count);
        Assert.Equal("丙乙丙", vm.Markdown);
        Assert.Empty(vm.FindMatches);
    }

    [Fact]
    public void ToggleFindBar_ClearsFindState()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "内容";
        vm.UpdateFindQuery("内");
        vm.ToggleFindBar();
        vm.ToggleFindBar();

        Assert.False(vm.FindBarVisible);
        Assert.Equal(string.Empty, vm.FindQuery);
        Assert.Empty(vm.FindMatches);
    }

    [Fact]
    public void PreviewMarkdown_StripsFrontMatter()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        var lines = new[] { "---", "title: 甲", "---", "", "正文标题", "" };
        vm.Markdown = string.Join('\n', lines);

        Assert.StartsWith("正文标题", vm.PreviewMarkdown.TrimStart());
        Assert.DoesNotContain("title:", vm.PreviewMarkdown);
        Assert.Single(vm.FrontMatterEntries);
    }

    [Fact]
    public void OutlineItems_ExtractedFromContent()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "# 甲\n\n## 乙\n";

        Assert.Equal(2, vm.OutlineItems.Count);
        Assert.Equal("1", vm.OutlineItems[0].Number);
        Assert.Equal("1.1", vm.OutlineItems[1].Number);
    }

    [Fact]
    public async Task OpenPathAsync_RecordsRecentFile()
    {
        var recentPath = Path.Combine(_root, "recent.json");
        var vm = CreateViewModel();
        var docPath = Path.Combine(_root, "doc.md");
        await File.WriteAllTextAsync(docPath, "# 文档");

        await vm.OpenPathAsync(docPath);

        var recent = new RecentFilesService(recentPath).GetRecent();
        Assert.Contains(docPath, recent);
    }
}
