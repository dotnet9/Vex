using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class FileTreeTests : IDisposable
{
    private readonly string _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-filetree-ws", Guid.NewGuid().ToString("N"));

    public FileTreeTests()
    {
        SettingsIsolation.Begin();
        Directory.CreateDirectory(Path.Combine(_workspaceRoot, "notes", "deep"));
        File.WriteAllText(Path.Combine(_workspaceRoot, "alpha.md"), "# Alpha\n\n顶层文档。\n");
        File.WriteAllText(Path.Combine(_workspaceRoot, "notes", "first.md"), "# First\n\n第一层文档。\n");
        File.WriteAllText(Path.Combine(_workspaceRoot, "notes", "deep", "buried.md"), "# Buried\n\n第二层文档。\n");
    }

    public void Dispose()
    {
        TestDirectory.Delete(_workspaceRoot);
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private sealed class TreeSession(
        WorkbenchViewModel vm,
        HeadlessPlatform platform,
        HeadlessWindow window,
        UIRoot root,
        ManualUIClock clock,
        IDisposable session,
        IDisposable renderer) : IDisposable
    {
        public WorkbenchViewModel Vm { get; } = vm;
        public HeadlessPlatform Platform { get; } = platform;
        public HeadlessWindow Window { get; } = window;
        public UIRoot Root { get; } = root;
        public ManualUIClock Clock { get; } = clock;
        private readonly IDisposable _session = session;
        private readonly IDisposable _renderer = renderer;

        public void Pump(int frames = 10)
        {
            for (var i = 0; i < frames; i++)
            {
                Clock.Advance(Platform.FrameInterval);
                Platform.RunFrame();
            }
        }

        public void Dispose()
        {
            _session.Dispose();
            _renderer.Dispose();
        }
    }

    private static WorkbenchViewModel CreateViewModel(string root)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(root, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private TreeSession Mount(bool expandNotes = false, bool expandDeep = false)
    {
        var expanded = new List<string>();
        if (expandNotes) expanded.Add(Path.Combine(_workspaceRoot, "notes"));
        if (expandDeep) expanded.Add(Path.Combine(_workspaceRoot, "notes", "deep"));
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with
        {
            FileListKey = "tree",
            WorkspaceRoots = Array.Empty<string>(),
            ExpandedFolders = expanded,
        });
        var vm = CreateViewModel(_workspaceRoot);
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_workspaceRoot, "templates"));
        var session = lifetime.Attach(new Probe(vm, templates), []);
        var tree = new TreeSession(vm, platform, window, root!, clock, session, renderer);
        tree.Pump();
        vm.OpenFolder(_workspaceRoot);
        tree.Pump();
        if (expandNotes)
        {
            tree.Pump(10);
        }
        return tree;
    }

    private static void CollectRows(Element element, List<Element> rows)
    {
        if (element.HasClass("folder-row") || element.HasClass("file-row"))
        {
            rows.Add(element);
        }
        foreach (var child in element.Children)
        {
            CollectRows(child, rows);
        }
    }

    private static string TextOf(Element element)
    {
        var text = string.Empty;
        if (element is TextNodeElement node)
        {
            text += node.Text;
        }
        if (element is AwAUI.UI.TextElement paragraph)
        {
            text += paragraph.Content;
        }
        foreach (var child in element.Children)
        {
            text += TextOf(child);
        }
        return text;
    }

    private static Element FirstByClass(Element element, string cls)
    {
        return element.CollectByClass(cls).FirstOrDefault()
            ?? throw new InvalidOperationException("元素不存在：" + cls);
    }

    [Fact]
    public void FolderRows_RenderMutedIconColumnBeforeTitle()
    {
        using var tree = Mount(expandNotes: true);
        var folderRows = tree.Root.RootElement.CollectByClass("folder-row");
        Assert.Equal(3, folderRows.Count);
        Assert.All(folderRows, row =>
        {
            var icons = row.CollectByClass("folder-ico");
            Assert.Equal(2, icons.Count);
            Assert.Contains(icons, icon => icon.HasClass("folder-ico-closed"));
            Assert.Contains(icons, icon => icon.HasClass("folder-ico-open"));
            Assert.True(row.Children[0].HasClass("git-lead"), "Git 前导槽应位于文件夹行首位");
            Assert.True(row.Children[1].HasClass("folder-ico"), "图标列应紧跟前导槽");
        });
        var fileRows = tree.Root.RootElement.CollectByClass("file-row");
        Assert.NotEmpty(fileRows);
        Assert.All(fileRows, row => Assert.Empty(row.CollectByClass("folder-ico")));
    }

    [Fact]
    public void TreeRows_AlignIconColumnsAndCompactHeight()
    {
        using var tree = Mount(expandNotes: true);
        var folderRows = tree.Root.RootElement.CollectByClass("folder-row");
        var fileRows = tree.Root.RootElement.CollectByClass("file-row");
        Assert.True(folderRows.Count >= 1 && fileRows.Count >= 1);

        var offsets = new System.Collections.Generic.List<double>();
        foreach (var row in folderRows.Concat(fileRows))
        {
            var rowRect = row.GetBoundingClientRect();
            var (min, max) = row.HasClass("folder-row") ? (23.5f, 24.5f) : (27.5f, 28.5f);
            Assert.InRange(rowRect.Height, min, max);
            if (rowRect.Width <= 0 || rowRect.X <= 0) continue;
            var typeIcons = row.CollectByClass("folder-ico")
                .Concat(row.CollectByClass("file-icon"))
                .Where(icon => icon.GetBoundingClientRect().Width > 0)
                .ToList();
            if (typeIcons.Count == 0) continue;
            offsets.Add(typeIcons[0].GetBoundingClientRect().X - rowRect.X);
        }
        Assert.True(offsets.Count >= 2, "icon samples");
        Assert.All(offsets, offset => Assert.True(Math.Abs(offset - offsets[0]) <= 1.0,
            $"icon slot offset inconsistent: {offset} vs {offsets[0]}"));
    }

    [Fact]
    public void TreeRows_OrderFoldersBeforeFilesWithCounts()
    {
        using var tree = Mount(expandNotes: true, expandDeep: true);
        var rows = new List<Element>();
        CollectRows(tree.Root.RootElement, rows);
        Assert.Equal(6, rows.Count);
        var kinds = rows.Select(r => r.HasClass("folder-row") ? "folder" : "file").ToList();
        Assert.Equal(new[] { "folder", "folder", "folder", "file", "file", "file" }, kinds);
        Assert.Equal("3", TextOf(FirstByClass(rows[0], "folder-count")));
        Assert.Equal("notes", TextOf(FirstByClass(rows[1], "folder-title")));
        Assert.Equal("2", TextOf(FirstByClass(rows[1], "folder-count")));
        Assert.Equal("deep", TextOf(FirstByClass(rows[2], "folder-title")));
        Assert.Equal("1", TextOf(FirstByClass(rows[2], "folder-count")));
        Assert.Contains("buried.md", TextOf(rows[3]));
        Assert.Contains("first.md", TextOf(rows[4]));
        Assert.Contains("alpha.md", TextOf(rows[5]));
    }

    [Fact]
    public void FileTreeStyles_DeclarePrototypeAlignment()
    {
        Assert.True(TryFindRepoRoot(out var repoRoot), "repository root not found");
        var markup = File.ReadAllText(Path.Combine(repoRoot, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "FileTreeView.awaui"));
        Assert.Contains(".tree-pane .aw-tree-view [part=\"indicator\"]", markup);
        Assert.Contains("width: 8px;", markup);
        Assert.Contains("[part=\"indicator\"]:not([data-state])", markup);
        Assert.Contains(".tree-pane .folder-ico", markup);
        Assert.Contains("width: 0.85em;", markup);
        Assert.Contains("height: 0.85em;", markup);
        Assert.Contains("height: 24px;", markup);
        Assert.Contains("color: var(--muted);", markup);
        Assert.Contains("line-height: 16px;", markup);
        Assert.Contains("padding: 0 7px;", markup);
        Assert.Contains("font-variant-numeric: tabular-nums;", markup);
        Assert.Contains("padding-inline-start: 16px;", markup);
        var source = File.ReadAllText(Path.Combine(repoRoot, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "FileTreeView.awaui.cs"));
        Assert.Contains("folder-ico-closed", source);
        Assert.Contains("folder-ico-open", source);
        Assert.Contains("FileIconCatalog.Load", source);
        Assert.Contains("folder-ico", source);
        Assert.Contains("SvgDocument.Parse", source);
    }

    private static bool TryFindRepoRoot(out string root)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }
        root = directory?.FullName ?? string.Empty;
        return directory is not null;
    }
}
