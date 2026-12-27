using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Css.Values;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Vex.Git;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class HeadlessGitPaneTests : IDisposable
{
    private const float ViewportWidth = 1180;
    private const float ViewportHeight = 760;

    private readonly string _root;
    private UIRoot? _mounted;

    public HeadlessGitPaneTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-headless-git", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        GitService.InitRepository(_root);
        using var repo = new LibGit2Sharp.Repository(_root);
        repo.Config.Set("user.name", "维刻测试");
        repo.Config.Set("user.email", "test@vex.local");
        File.WriteAllText(Path.Combine(_root, "基线.md"), "# 基线\n");
        using var git = new GitService(_root);
        git.CommitPaths([Path.Combine(_root, "基线.md")], "基线提交");
        File.WriteAllText(Path.Combine(_root, "甲.md"), "甲\n");
        File.WriteAllText(Path.Combine(_root, "基线.md"), "# 基线\n\n新增。\n");
    }

    public void Dispose()
    {
        _mounted?.Unmount();
        TestDirectory.Delete(_root);
    }

    private static string[] StyleSources()
    {
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        return Directory.GetFiles(stylesDirectory, "*.css");
    }

    private static readonly List<string> _diagnostics = [];

    private (UIRoot Root, WorkbenchViewModel Vm) Mount()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        foreach (var css in StyleSources())
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(ViewportWidth, ViewportHeight), 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.UnhandledError += diagnostics => _diagnostics.Add(diagnostics.ToString());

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
        vm.OpenFolder(_root);

        root.Mount(new WorkbenchView { Vm = vm });
        _mounted = root;
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return (root, vm);
    }

    private static List<string> CollectTexts(Element element)
    {
        var result = new List<string>();
        if (element is TextNodeElement text)
        {
            result.Add(text.Text);
        }
        foreach (var child in element.Children)
        {
            result.AddRange(CollectTexts(child));
        }
        return result;
    }

    [Fact]
    public void GitPane_HidesWorkspacePanesWhenVisible()
    {
        var (root, vm) = Mount();
        Assert.NotNull(root.RootElement.ByClass("instant-pane-root"));
        vm.ToggleGit();
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("git-workspace"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("editor-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("left-column"));
        vm.ToggleGit();
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("instant-pane-root"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("git-workspace"));
    }

    [Fact]
    public void GitPane_ShowsTopbarTabsAndChangeRows()
    {
        var (root, vm) = Mount();
        vm.ToggleGit();
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var texts = CollectTexts(root.RootElement.ByClass("git-workspace"));
        Console.WriteLine("[DIAG] texts=" + string.Join("|", texts));
        Assert.Contains(Path.GetFileName(_root), texts);
        Assert.Contains("变更", texts);
        Assert.Contains("历史", texts);
        Assert.Contains("提交 1 个文件到 main", string.Join("", texts));
        Assert.Contains("发布仓库…", texts);
        Assert.Equal(2, root.RootElement.CollectByClass("git-row").Count);
        Assert.Contains(root.RootElement.CollectByClass("git-status"), item => item.MapHas("m"));
        Assert.Contains(root.RootElement.CollectByClass("git-status"), item => item.MapHas("u"));
    }

    [Fact]
    public void GitPane_NonRepositoryShowsInitHero()
    {
        var plain = Path.Combine(Path.GetTempPath(), "vex-headless-git-plain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            var (root, vm) = Mount();
            vm.OpenFolder(plain);
            vm.ToggleGit();
            for (var i = 0; i < 10 && root.NeedsFrame; i++)
            {
                root.RunFrame();
            }
            var texts = CollectTexts(root.RootElement.ByClass("git-workspace"));
            Assert.Contains("未初始化仓库", texts);
            Assert.Contains("此文件夹还不是 Git 仓库", texts);
            Assert.Contains("初始化本地仓库", texts);
            Assert.Contains("添加远程…", texts);
        }
        finally
        {
            _mounted?.Unmount();
            _mounted = null;
            TestDirectory.Delete(plain);
        }
    }

    [Fact]
    public void GitPane_ViewModelDiffPopulatesAfterSelection()
    {
        var (root, vm) = Mount();
        vm.ToggleGit();
        var change = vm.Git.Changes.Single(item => item.Name == "基线.md");
        vm.Git.SelectChange(change.Path);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var diff = root.RootElement.ByClass("git-diff");
        var texts = CollectTexts(diff);
        Assert.Contains("新增。", texts);
        Assert.NotEmpty(root.RootElement.CollectByClass("add"));
    }

    [Fact]
    public void GitPane_DiffTokensResolveSyntaxColors()
    {
        var (root, vm) = Mount();
        vm.ToggleGit();
        var change = vm.Git.Changes.Single(item => item.Name == "基线.md");
        vm.Git.SelectChange(change.Path);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var colors = new Dictionary<string, CssColor>();
        void Collect(Element element)
        {
            if (element.ComputedStyle is { } style)
            {
                foreach (var name in element.Classes.Where(item => item.StartsWith("tk", StringComparison.Ordinal)))
                {
                    colors.TryAdd(name, style.Color);
                }
            }
            foreach (var child in element.ElementChildren) Collect(child);
        }
        Collect(root.RootElement.ByClass("git-diff"));
        Assert.Contains("tk-keyword", colors.Keys);
        Assert.NotEqual(colors["tk"], colors["tk-keyword"]);
    }
}
