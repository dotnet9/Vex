using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchChapterTests : IDisposable
{
    private readonly string _root;

    public WorkbenchChapterTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-chapter-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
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

    private const string Sample = "# 计划\n\n引言。\n\n## 背景\n\n背景正文。\n\n### 由来\n\n由来正文。\n\n### 现状\n\n## 方案\n\n方案正文。\n";

    [Fact]
    public void RenameChapter_UpdatesHeadingAndKeepsSelection()
    {
        var vm = CreateViewModel(Sample);
        var start = vm.BuildChapterMap().Root.Children[0].Start;
        vm.RenameChapter(start, "  缘起  ");
        Assert.Contains("## 缘起", vm.Markdown);
        Assert.DoesNotContain("背景", vm.Markdown.Split('\n').First(line => line.StartsWith("## ")));
        Assert.Equal(start, vm.SelectedChapterStart);
        Assert.Equal("缘起", vm.ChapterTitle(start));
        Assert.Contains("章节标题", vm.StatusText);
    }

    [Fact]
    public void RenameChapter_RejectsBlankTitleWithoutChangingText()
    {
        var vm = CreateViewModel(Sample);
        var start = vm.BuildChapterMap().Root.Children[0].Start;
        var before = vm.Markdown;
        vm.RenameChapter(start, "   ");
        Assert.Equal(before, vm.Markdown);
        Assert.Contains("不能为空", vm.StatusText);
    }

    [Fact]
    public void AddChapter_ChildAppendsAfterDescendants()
    {
        var vm = CreateViewModel(Sample);
        var rootStart = vm.BuildChapterMap().Root.Start;
        vm.AddChapter(rootStart, child: true);
        var document = new MarkdownChapterDocument(vm.Markdown);
        Assert.Equal("新章节", document.Chapters.Last().Title);
        Assert.Equal(2, document.Chapters.Last().Level);
        Assert.True(vm.SelectedChapterStart >= 0);
        Assert.Equal(vm.SelectedChapterStart, document.Chapters.Last().Start);
        Assert.Contains("子章节", vm.StatusText);
    }

    [Fact]
    public void AddChapter_SiblingAppendsAfterSubtreeAtSameLevel()
    {
        var vm = CreateViewModel(Sample);
        var background = vm.BuildChapterMap().Root.Children[0];
        vm.AddChapter(background.Start, child: false);
        var document = new MarkdownChapterDocument(vm.Markdown);
        var added = document.Chapters.First(item => item.Title == "新章节");
        Assert.Equal(2, added.Level);
        Assert.Equal("新章节", document.Chapters[document.Chapters.Count - 2].Title);
        Assert.Equal("方案", document.Chapters.Last().Title);
        Assert.Contains("同级章节", vm.StatusText);
    }

    [Fact]
    public void AddChapter_BlocksChildBeyondLevelSix()
    {
        var markdown = "# 一\n\n## 二\n\n### 三\n\n#### 四\n\n##### 五\n\n###### 六\n";
        var vm = CreateViewModel(markdown);
        var six = new MarkdownChapterDocument(vm.Markdown).Chapters.Last();
        var before = vm.Markdown;
        vm.AddChapter(six.Start, child: true);
        Assert.Equal(before, vm.Markdown);
        Assert.Contains("上限", vm.StatusText);
    }

    [Fact]
    public void DeleteChapter_RemovesSubtreeAndSelectsParent()
    {
        var vm = CreateViewModel(Sample);
        var tree = vm.BuildChapterMap();
        var background = tree.Root.Children[0];
        var childStart = background.Children[0].Start;
        vm.DeleteChapter(background.Start, keepContent: false);
        Assert.DoesNotContain("## 背景", vm.Markdown);
        Assert.DoesNotContain("### 由来", vm.Markdown);
        Assert.DoesNotContain("背景正文", vm.Markdown);
        Assert.Null(new MarkdownChapterDocument(vm.Markdown).At(childStart));
        Assert.Equal(tree.Root.Start, vm.SelectedChapterStart);
    }

    [Fact]
    public void DeleteChapter_KeepContentRemovesHeadingOnly()
    {
        var vm = CreateViewModel("# 根\n\n## 甲\n\n甲正文。\n\n## 乙\n");
        var child = vm.BuildChapterMap().Root.Children[0];
        vm.DeleteChapter(child.Start, keepContent: true);
        Assert.DoesNotContain("## 甲", vm.Markdown);
        Assert.Contains("甲正文", vm.Markdown);
        Assert.Contains("## 乙", vm.Markdown);
    }

    [Fact]
    public void DeleteChapter_RootIsIgnored()
    {
        var vm = CreateViewModel(Sample);
        var rootStart = vm.BuildChapterMap().Root.Start;
        var before = vm.Markdown;
        vm.DeleteChapter(rootStart, keepContent: false);
        Assert.Equal(before, vm.Markdown);
    }

    [Fact]
    public void MoveChapter_BeforeAfterChildPositions()
    {
        var vm = CreateViewModel("# 根\n\n## 甲\n\n甲文。\n\n## 乙\n\n乙文。\n\n## 丙\n");
        var bing = vm.BuildChapterMap().Root.Children[2];
        vm.MoveChapter(bing.Start, FindChapter(vm, "甲").Start, "before");
        Assert.Equal(["丙", "甲", "乙"], ChapterTitles(vm));
        vm.MoveChapter(vm.SelectedChapterStart, FindChapter(vm, "甲").Start, "after");
        Assert.Equal(["甲", "丙", "乙"], ChapterTitles(vm));
        vm.MoveChapter(vm.SelectedChapterStart, FindChapter(vm, "甲").Start, "child");
        Assert.Equal(["甲", "乙"], ChapterTitles(vm));
        Assert.Equal("丙", FindChapter(vm, "丙").Title);
        Assert.Equal(3, new MarkdownChapterDocument(vm.Markdown).At(vm.SelectedChapterStart)?.Level);
    }

    [Fact]
    public void MoveChapter_IntoOwnSubtreeIsNoop()
    {
        var vm = CreateViewModel(Sample);
        var tree = vm.BuildChapterMap();
        var background = tree.Root.Children[0];
        var child = background.Children[0];
        var before = vm.Markdown;
        vm.MoveChapter(background.Start, child.Start, "after");
        Assert.Equal(before, vm.Markdown);
    }

    [Fact]
    public void MoveChapter_BlocksDescendantOverflow()
    {
        var markdown = "# 一\n\n## 二\n\n### 三\n\n#### 四\n\n##### 五\n\n###### 六\n\n## 乙\n";
        var vm = CreateViewModel(markdown);
        var yi = FindChapter(vm, "乙");
        var six = FindChapter(vm, "六");
        var before = vm.Markdown;
        vm.MoveChapter(yi.Start, six.Start, "child");
        Assert.Equal(before, vm.Markdown);
        Assert.Contains("上限", vm.StatusText);
    }

    [Fact]
    public void PromoteAndDemote_ChangeLevelWithSubtree()
    {
        var vm = CreateViewModel(Sample);
        var tree = vm.BuildChapterMap();
        var youlai = tree.Root.Children[0].Children[0];
        vm.PromoteChapter(youlai.Start);
        var document = new MarkdownChapterDocument(vm.Markdown);
        Assert.Equal(2, document.At(vm.SelectedChapterStart)?.Level);
        Assert.Equal("由来", document.At(vm.SelectedChapterStart)?.Title);
        vm.DemoteChapter(vm.SelectedChapterStart);
        Assert.Equal(3, new MarkdownChapterDocument(vm.Markdown).At(vm.SelectedChapterStart)?.Level);
    }

    [Fact]
    public void MoveChapterSibling_ReordersWithinParent()
    {
        var vm = CreateViewModel("# 根\n\n## 甲\n\n## 乙\n\n## 丙\n");
        var yi = FindChapter(vm, "乙");
        vm.MoveChapterSibling(yi.Start, -1);
        Assert.Equal(["乙", "甲", "丙"], ChapterTitles(vm));
        vm.MoveChapterSibling(vm.SelectedChapterStart, 1);
        Assert.Equal(["甲", "乙", "丙"], ChapterTitles(vm));
    }

    [Fact]
    public void SetChapterBody_ReplacesBodyKeepingSubChapters()
    {
        var vm = CreateViewModel(Sample);
        var rootStart = vm.BuildChapterMap().Root.Start;
        vm.SetChapterBody(rootStart, "新的引言内容。");
        Assert.Contains("新的引言内容。", vm.Markdown);
        Assert.Contains("### 由来", vm.Markdown);
        Assert.DoesNotContain("引言。", vm.Markdown);
        Assert.Equal("新的引言内容。", vm.ChapterBody(rootStart));
    }

    [Fact]
    public void ChapterQueries_ReportStructure()
    {
        var vm = CreateViewModel(Sample);
        var tree = vm.BuildChapterMap();
        var rootStart = tree.Root.Start;
        var background = tree.Root.Children[0];
        var youlai = background.Children[0];
        Assert.True(vm.ChapterIsRoot(rootStart));
        Assert.False(vm.ChapterIsRoot(background.Start));
        Assert.False(vm.ChapterCanPromote(rootStart));
        Assert.True(vm.ChapterCanPromote(youlai.Start));
        Assert.True(vm.ChapterCanPromote(background.Start));
        Assert.False(vm.ChapterCanDemote(youlai.Start));
        Assert.True(vm.ChapterCanMove(youlai.Start, 1));
        Assert.False(vm.ChapterCanMove(youlai.Start, -1));
        Assert.Equal(2, vm.ChapterDescendantCount(background.Start));
        Assert.True(vm.ChapterLine(background.Start) >= 1);
        Assert.Equal("背景正文。", vm.ChapterBody(background.Start));
        Assert.Equal(0, vm.ChapterLevel(-99));
    }

    private static MarkdownChapterDocument.Chapter FindChapter(WorkbenchViewModel vm, string title)
    {
        return new MarkdownChapterDocument(vm.Markdown).Chapters.First(item => item.Title == title);
    }

    private static List<string> ChapterTitles(WorkbenchViewModel vm)
    {
        return new MarkdownChapterDocument(vm.Markdown).Chapters
            .Where(item => item.Level == 2)
            .Select(item => item.Title)
            .ToList();
    }
}
