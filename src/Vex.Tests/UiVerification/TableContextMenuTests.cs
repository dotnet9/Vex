using System;
using System.IO;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class TableContextMenuTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public TableContextMenuTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-table-menu-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount(string markdown)
    {
        _session?.Dispose();
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.SetMarkdown(markdown);
        vm.SetStatus(vm.T(Lang.WorkbenchViewModel.WorkbenchReady));
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
        using var renderer = new SoftwareRenderBackend();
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
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(vm, templates), []);
        Assert.NotNull(root);
        Pump(root, clock, platform);
        return (root, vm, window, clock, platform);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform)
    {
        for (var i = 0; i < 12 && root.NeedsFrame; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private static void RightClick(HeadlessWindow window, Point point)
    {
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void LeftClick(HeadlessWindow window, Point point)
    {
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static Point Center(Element element)
    {
        var rect = element.GetBoundingClientRect();
        return new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    [Fact]
    public void CellEditCommitsEscapedPipesAndTabKeepsGridNavigation()
    {
        var (root, vm, window, clock, platform) = Mount("| A | B |\n| --- | --- |\n| 1 | 2 |");
        LeftClick(window, Center(root.RootElement.CollectByClass("grid-cell")[2]));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("grid-editing"));
        window.SendText("a|b");
        window.TypeKey(PhysicalKey.Tab);
        Pump(root, clock, platform);
        Assert.Contains(@"a\|b", vm.Markdown);
        Assert.Single(root.RootElement.CollectByClass("grid-editing"));
        window.SendText("取消");
        window.TypeKey(PhysicalKey.Escape);
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("grid-editing"));
        Assert.DoesNotContain("取消", vm.Markdown);
        Assert.Contains("2 |", vm.Markdown);
    }

    [Fact]
    public void CellRightClickOpensMenuAndRowAboveInserts()
    {
        var (root, vm, window, clock, platform) = Mount("| A | B |\n| --- | --- |\n| 1 | 2 |\n| 3 | 4 |");
        var cells = root.RootElement.CollectByClass("grid-cell");
        Assert.True(cells.Count >= 6, "cells=" + cells.Count);
        RightClick(window, Center(cells[2]));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("grid-context-menu"));

        LeftClick(window, Center(root.RootElement.ByClass("act-row-above")));
        Pump(root, clock, platform);

        Assert.Contains("|     |     |", vm.Markdown);
        Assert.Equal(5, vm.Markdown.Split('\n').Length);
        Assert.Empty(root.RootElement.CollectByClass("grid-context-menu"));
    }

    [Fact]
    public void AlignCenterRewritesSeparatorRow()
    {
        var (root, vm, window, clock, platform) = Mount("| A | B |\n| --- | --- |\n| 1 | 2 |");
        RightClick(window, Center(root.RootElement.CollectByClass("grid-cell")[1]));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("act-align-center")));
        Pump(root, clock, platform);
        Assert.Contains(":---:", vm.Markdown);
    }

    [Fact]
    public void BlockMenuConvertsParagraphToQuote()
    {
        var (root, vm, window, clock, platform) = Mount("普通段落文字");
        RightClick(window, Center(root.RootElement.ByClass("plain-paragraph")));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("block-context-menu"));
        LeftClick(window, Center(root.RootElement.ByClass("act-convert")));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("act-to-quote")));
        Pump(root, clock, platform);
        Assert.True(vm.Markdown.StartsWith("> "), vm.Markdown);
    }

    [Fact]
    public void BlockMenuDeleteRemovesContent()
    {
        var (root, vm, window, clock, platform) = Mount("第一段\n\n第二段");
        RightClick(window, Center(root.RootElement.CollectByClass("plain-paragraph")[0]));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("act-block-delete")));
        Pump(root, clock, platform);
        Assert.DoesNotContain("第一段", vm.Markdown);
        Assert.Contains("第二段", vm.Markdown);
    }
}
