using System.Text;
using CodeWF.Toolkit.EventBus;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchViewModelTests : IDisposable
{
    private readonly string _root;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public WorkbenchViewModelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "章节"));
        File.WriteAllText(Path.Combine(_root, "主文档.md"), "# 主文档");
        File.WriteAllText(Path.Combine(_root, "章节", "次文档.md"), "## 次");
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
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
        _sessions.Add(vm);
        return vm;
    }

    [Fact]
    public void SpanStylesMergeToggleUndoAndRejectStaleSelections()
    {
        var vm = CreateViewModel();
        vm.SetMarkdown("前**中文**后");
        var original = vm.Markdown;
        var selection = new Vex.Core.Messaging.EditorSelectionInfo("**中文**", 1, 6);
        Assert.False(vm.ApplyInlineStyle(selection, "color", "url(value)"));
        Assert.True(vm.ApplyInlineStyle(selection, "color", "#D52515"));
        var red = vm.Markdown;
        Assert.False(vm.ApplyInlineStyle(selection, "font-size", "16px"));
        var inner = selection with { StartOffset = red.IndexOf("**", StringComparison.Ordinal) };
        Assert.True(vm.ApplyInlineStyle(inner, "font-size", "16px"));
        Assert.Equal("前<span style=\"color:#D52515;font-size:16px\">**中文**</span>后", vm.Markdown);
        vm.Undo();
        Assert.Equal(red, vm.Markdown);
        Assert.True(vm.ApplyInlineStyle(inner, "color", "#d52515"));
        Assert.Equal(original, vm.Markdown);
    }

    [Fact]
    public void TableReplacesSelectionAsSingleUndoAndRetainsNewlines()
    {
        var vm = CreateViewModel();
        vm.SetMarkdown("标题\r\n\r\n占位\r\n\r\n后文");
        var original = vm.Markdown;
        var selection = new Vex.Core.Messaging.EditorSelectionInfo("占位", original.IndexOf("占位", StringComparison.Ordinal), 2);
        Assert.False(vm.InsertTable(selection, new TableDimensions(101, 2)));
        Assert.True(vm.InsertTable(selection, new TableDimensions(2, 2)));
        Assert.Contains("| --- | --- |\r\n", vm.Markdown);
        Assert.EndsWith("\r\n\r\n后文", vm.Markdown);
        vm.Undo();
        Assert.Equal(original, vm.Markdown);
    }

    [Fact]
    public async Task WorkspaceSearchCombinesRootsAndCancelsStaleQueries()
    {
        var vm = CreateViewModel();
        var first = Directory.CreateDirectory(Path.Combine(_root, "a"));
        var second = Directory.CreateDirectory(Path.Combine(_root, "b"));
        File.WriteAllText(Path.Combine(first.FullName, "demo.md"), "body");
        File.WriteAllText(Path.Combine(second.FullName, "body.md"), "demo");
        vm.MountRoot(first.FullName);
        vm.MountRoot(second.FullName);
        await vm.SearchWorkspaceAsync("demo", false);
        Assert.Equal("demo.md", Assert.Single(vm.WorkspaceSearchResults).FileName);
        await vm.SearchWorkspaceAsync("demo");
        Assert.Equal(2, vm.WorkspaceSearchResults.Length);
        var pending = vm.SearchWorkspaceAsync("body");
        await vm.SearchWorkspaceAsync("");
        await pending;
        Assert.Empty(vm.WorkspaceSearchResults);
        Assert.False(vm.IsSearching);
    }

    [Fact]
    public void NestedOutlineCanRevealFoldedMatchesAndNavigateRepeatedTitles()
    {
        var vm = CreateViewModel();
        const string source = "# 父级\r\n## 同名\r\n### 隐藏\r\n## 同名\r\n";
        vm.SetMarkdown(source);
        vm.RestoreOutline(["1.1"]);
        Assert.Equal(3, vm.OutlineRows.Length);
        vm.FilterOutline("隐藏");
        Assert.Equal(3, Assert.Single(vm.OutlineRows).Item.Line);
        vm.FilterOutline("同名");
        Assert.Equal(2, vm.OutlineRows.Length);
        var navigations = new List<int>();
        vm.OutlineNavigated += navigations.Add;
        vm.NavigateToOutline(vm.OutlineRows[1].Item);
        vm.NavigateToOutline(vm.OutlineRows[1].Item);
        Assert.Equal(2, navigations.Count);
        Assert.Equal(source.LastIndexOf("## 同名", StringComparison.Ordinal), navigations[1]);
        vm.FilterOutline("");
        Assert.Equal(3, vm.OutlineRows.Length);
        Assert.Equal(source, vm.Markdown);
    }

    [Fact]
    public void NewDocument_StartsWithReadyStatusAndNoPath()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        Assert.False(vm.HasPath);
        Assert.False(vm.IsDirty);
        Assert.Equal("就绪", vm.StatusText);
        Assert.Contains("未命名", vm.TitleText);
        Assert.StartsWith("维刻 Vex", vm.TitleText);
    }

    [Fact]
    public void MarkdownSetter_PublishesThroughBusAndUpdatesCounts()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        vm.Markdown = "你好 hello world\n维刻 123";

        Assert.True(vm.IsDirty);
        Assert.Equal(7, vm.WordCount);
        Assert.Equal(21, vm.CharacterCount);
        Assert.Contains("*", vm.TitleText);
    }

    [Fact]
    public void OpenPathAsync_LoadsDocumentAndTitle()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        vm.OpenPathAsync(Path.Combine(_root, "主文档.md")).GetAwaiter().GetResult();

        Assert.True(vm.HasPath);
        Assert.Equal("主文档.md", vm.FileName);
        Assert.False(vm.IsDirty);
        Assert.DoesNotContain("*", vm.TitleText);
        Assert.Contains("主文档.md", vm.TitleText);
    }

    [Fact]
    public async Task SaveThenEdit_RoundTripsDirtyAndStatus()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "总线保存正文";
        var path = Path.Combine(_root, "输出.md");

        await vm.SaveAsAsync(path);

        Assert.StartsWith("已保存", vm.StatusText);
        Assert.True(vm.HasPath);
        Assert.False(vm.IsDirty);
        Assert.Equal("总线保存正文", await File.ReadAllTextAsync(path));

        vm.Markdown = "再次编辑";
        Assert.True(vm.IsDirty);
        Assert.Contains("*", vm.TitleText);
    }

    [Fact]
    public async Task SaveAsync_WithoutPathDoesNothing()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        await vm.SaveAsync();

        Assert.False(vm.HasPath);
    }

    [Fact]
    public async Task ReplacingRootsProtectsOnlyDocumentsThatWouldClose()
    {
        var vm = CreateViewModel();
        var other = Path.Combine(_root, "章节");
        try
        {
            vm.SetMarkdown("未命名");
            vm.ReplaceWorkspace(_root);
            Assert.Equal("未命名", vm.Markdown);
            vm.MountWorkspaceFolder(other);
            Assert.Equal(2, vm.MountedRootPaths.Count);
            vm.NewDocument();
            await vm.OpenPathAsync(Path.Combine(_root, "主文档.md"));
            vm.SetMarkdown("未保存");
            vm.ReplaceWorkspace(other);
            Assert.Equal(2, vm.MountedRootPaths.Count);
            Assert.Equal("未保存", vm.Markdown);
            vm.ReplaceWorkspace(other, true);
            Assert.Equal(other, Assert.Single(vm.MountedRootPaths));
            Assert.False(vm.HasPath);
        }
        finally { vm.StopWatching(); }
    }

    [Fact]
    public void OpenFolder_PopulatesTree()
    {
        var vm = CreateViewModel();

        vm.OpenFolder(_root);

        Assert.Equal(_root, vm.RootPath);
        Assert.NotNull(vm.TreeRoot);
        Assert.Contains("主文档.md", vm.TreeRoot!.Children.Select(c => c.Name));
        Assert.Contains("章节", vm.TreeRoot.Children.Select(c => c.Name));
    }

    [Fact]
    public void WordCount_MixedCjkLatinDigits()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        vm.Markdown = "你好 hello\n123 维刻";

        Assert.Equal(6, vm.WordCount);
    }

    [Fact]
    public void WordCount_EmptyContentIsZero()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        Assert.Equal(0, vm.WordCount);
        Assert.Equal(0, vm.CharacterCount);
    }

    [Fact]
    public void LanguageSwitch_RefreshesTitle()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.I18n.SetCulture("en-US");
        Assert.Equal("Untitled", vm.T("Lang.WorkbenchViewModel.WorkbenchUntitledTitle"));
    }

    [Fact]
    public async Task SwitchingDocumentWhileSaveIsInFlightKeepsBothDocumentsIntact()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "长文.md");
        var body = string.Concat(Enumerable.Repeat("段落内容，用于拉长写入窗口。", 20000));
        await File.WriteAllTextAsync(path, body, TestContext.Current.CancellationToken);
        await vm.OpenPathAsync(path);
        vm.SetMarkdown(body + "\r\n\r\n新结尾");
        var saving = vm.SaveAsync();
        while (!vm.Store.Saving && !saving.IsCompleted)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        var otherPath = Path.Combine(_root, "第二份.md");
        await File.WriteAllTextAsync(otherPath, "第二份", TestContext.Current.CancellationToken);

        await vm.OpenPathAsync(otherPath);
        await saving;

        Assert.False(vm.Store.Saving);
        Assert.Equal("第二份", vm.Markdown);
        Assert.Equal(otherPath, vm.FilePath);
        var final = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        Assert.True(final == body || final == body + "\r\n\r\n新结尾",
            $"partial write detected, length={final.Length}");
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
        if (final == body)
        {
            var draft = vm.ListDrafts().FirstOrDefault(draft => draft.FilePath is not null
                && string.Equals(Path.GetFullPath(draft.FilePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(draft);
            Assert.EndsWith("新结尾", draft!.Markdown, StringComparison.Ordinal);
        }
    }
}
