using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Css.Values;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Text.Testing;
using AwAUI.Themes.Fluent;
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

    [Fact]
    public void DumpGitPaneGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_GIT_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var scene = int.TryParse(Environment.GetEnvironmentVariable("VEX_GIT_PROBE_SCENE"), out var parsedScene) ? parsedScene : 30;
        var anchorClass = Environment.GetEnvironmentVariable("VEX_GIT_PROBE_ANCHOR") ?? "git-workspace";
        var depthLimit = int.TryParse(Environment.GetEnvironmentVariable("VEX_GIT_PROBE_DEPTH"), out var parsedDepth) ? parsedDepth : 6;
        var styleClasses = Environment.GetEnvironmentVariable("VEX_GIT_PROBE_CLASSES")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var directory = Directory.CreateTempSubdirectory("vex-git-probe-");
        SettingsIsolation.Begin();
        try
        {
            AwA.Arc.ArcTheme.Register();
            TitleBar.WindowsChromeOverride = true;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            theme.SetPalette("indigo");
            theme.Set(Environment.GetEnvironmentVariable("VEX_GIT_PROBE_THEME") ?? "light");
            var language = new I18nService();
            language.SetCulture("zh-CN");
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            var vm = new WorkbenchViewModel(store, files, language, recent, drafts, theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
            var folder = directory.CreateSubdirectory("samples");
            foreach (var filename in new[] { ".NET 历史与版本关系", "Avalonia 跨平台之道", "C# 语言之美", "Mermaid 图表图鉴", "主题设计笔记", "图文与链接", "排版与写作", "数学与化学" })
                File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
            vm.MountRoot(folder.FullName);
            store.SaveAsync(Path.Combine(folder.FullName, "排版与写作.md"), sample).GetAwaiter().GetResult();
            vm.SetTypography("Simple");
            var repoRoot = WorkbenchParityTests.PrepareRepository(directory, scene);
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var diagnostics = new List<string>();
            UIRoot? root = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = clock;
                    root.Diagnostic += d =>
                    {
                        if (d.Severity == DiagnosticSeverity.Error) diagnostics.Add(d.ToString());
                    };
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new ProbePreview(vm, templates), []);
            Assert.NotNull(root);
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            for (var i = 0; i < 12; i++) Pump();
            vm.OpenFolder(repoRoot);
            vm.ToggleGit();
            for (var i = 0; i < 60 && root.RootElement.CollectByClass("change-item").Count == 0; i++) Pump();
            void Click(Element element)
            {
                var rect = element.GetBoundingClientRect();
                var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Pump();
            }
            if (scene == 31) vm.Git.SelectChange(vm.Git.Changes.Single(item => item.Name == "架构设计.md").Path);
            if (scene == 32) vm.Git.SelectChange(vm.Git.Changes.Single(item => item.Name.EndsWith(".png", StringComparison.Ordinal)).Path);
            if (scene == 33) Click(root.RootElement.CollectByClass("git-tab")[1]);
            if (scene == 34) Click(root.RootElement.ByClass("git-branch"));
            for (var i = 0; i < 30; i++) Pump();
            root.FocusManager.ClearFocus();
            for (var i = 0; i < 3; i++) Pump();
            var lines = new List<string> { $"== anchor {anchorClass} count={root.RootElement.CollectByClass(anchorClass).Count}" };
            if (Environment.GetEnvironmentVariable("VEX_GIT_PROBE_ROWS") == "1")
            {
                foreach (var hunk in vm.Git.CurrentDiff?.Hunks ?? [])
                    foreach (var line in hunk.Lines)
                        lines.Add("== row " + line.Kind + line.Text);
            }
            void Describe(Element element, int depth)
            {
                var rect = element.GetBoundingClientRect();
                var css = element.ComputedStyle;
                var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
                lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{new string(' ', depth * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={rect.X:F2} y={rect.Y:F2} w={rect.Width:F2} h={rect.Height:F2} fs={css?.FontSize} lh={css?.LineHeight} fw={css?.FontWeight} mt={css?.MarginTop} mb={css?.MarginBottom} pt={css?.PaddingTop} pb={css?.PaddingBottom} pl={css?.PaddingLeft} color={css?.Color} bg={css?.BackgroundColor} btw={css?.BorderTopWidth} blw={css?.BorderLeftWidth} radius={css?.BorderTopLeftRadius} minh={css?.MinHeight}{(text.Length > 0 ? " \"" + text[..Math.Min(text.Length, 20)] + "\"" : string.Empty)}"));
                if (depth >= depthLimit) return;
                foreach (var child in element.ElementChildren) Describe(child, depth + 1);
            }
            foreach (var anchor in root.RootElement.CollectByClass(anchorClass).Take(1)) Describe(anchor, 0);
            if (styleClasses.Length > 0)
            {
                var all = new List<Element>();
                void CollectAll(Element element)
                {
                    all.Add(element);
                    foreach (var child in element.ElementChildren) CollectAll(child);
                }
                CollectAll(root.RootElement);
                foreach (var element in all.Where(item => item.Classes.Any(styleClasses.Contains)).Take(24))
                {
                    var css = element.ComputedStyle;
                    lines.Add($"== style [{string.Join(" ", element.Classes)}]");
                    if (css is null) continue;
                    foreach (var property in css.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    {
                        object? value;
                        try { value = property.GetValue(css); }
                        catch (Exception exception)
                        {
                            lines.Add($"   {property.Name} = !{exception.GetType().Name}: {exception.Message}");
                            continue;
                        }
                        if (value is null) continue;
                        var text = value.ToString() ?? string.Empty;
                        if (text.Length is 0 or > 160) continue;
                        lines.Add($"   {property.Name} = {text}");
                    }
                }
            }
            foreach (var diagnostic in diagnostics) lines.Add("== diagnostic " + diagnostic);
            var tokenColors = new Dictionary<string, string>();
            void CollectTokens(AwAUI.UI.Element element)
            {
                if (element.ComputedStyle is { } style)
                {
                    foreach (var name in element.Classes.Where(item => item.StartsWith("tk", StringComparison.Ordinal)))
                    {
                        tokenColors.TryAdd(name, style.Color.ToString() ?? string.Empty);
                    }
                }
                foreach (var child in element.ElementChildren) CollectTokens(child);
            }
            CollectTokens(root.RootElement);
            foreach (var (name, color) in tokenColors) lines.Add($"== token {name} = {color}");
            File.WriteAllLines(output, lines);
        }
        finally
        {
            SettingsIsolation.End();
            TestDirectory.Delete(directory);
        }
    }
}

internal sealed class ProbePreview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
    }
}
