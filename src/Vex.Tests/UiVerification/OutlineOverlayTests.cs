using System;
using System.IO;
using AwAUI;
using AwAUI.Headless;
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
public sealed class OutlineOverlayTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public OutlineOverlayTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-outline-overlay-");
        SettingsIsolation.Begin();
    }

    public void Dispose()
    {
        _session?.Dispose();
        SettingsIsolation.End();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessPlatform Platform, ManualUIClock Clock, HeadlessWindow Window) Mount(int width, int height)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var folder = _directory.CreateSubdirectory("samples");
        var path = Path.Combine(folder.FullName, "排版与写作.md");
        File.WriteAllText(path, "# 标题一\n\n## 标题二\n\n正文。\n");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(width, height) });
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
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(vm), []);
        Assert.NotNull(root);
        return (root!, vm, platform, clock, window);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private static void Click(UIRoot root, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, Element element)
    {
        var rect = element.GetBoundingClientRect();
        var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(root, clock, platform, 8);
    }

    [Fact]
    public void NarrowWindow_OpensOutlineAsOverlay()
    {
        var (root, vm, platform, clock, window) = Mount(1000, 760);
        Pump(root, clock, platform, 12);
        Click(root, window, clock, platform, root.RootElement.ByClass("outline-toggle"));
        var overlay = root.RootElement.CollectByClass("outline-overlay");
        Assert.Single(overlay);
        Assert.Equal("dialog", overlay[0].GetAttribute("role"));
        Assert.True(root.RootElement.CollectByClass("outline-pane").Count == 1);
        Click(root, window, clock, platform, root.RootElement.ByClass("main-column"));
        Assert.Empty(root.RootElement.CollectByClass("outline-overlay"));
        Assert.Empty(root.RootElement.CollectByClass("outline-pane"));
    }

    [Fact]
    public void WideWindow_KeepsOutlineDocked()
    {
        var (root, vm, platform, clock, window) = Mount(1440, 900);
        Pump(root, clock, platform, 12);
        Click(root, window, clock, platform, root.RootElement.ByClass("outline-toggle"));
        Assert.Empty(root.RootElement.CollectByClass("outline-overlay"));
        Assert.True(root.RootElement.CollectByClass("outline-pane").Count == 1);
    }

    [Fact]
    public void ResizingToNarrow_MovesOutlineIntoOverlay()
    {
        var (root, vm, platform, clock, window) = Mount(1440, 900);
        Pump(root, clock, platform, 12);
        Click(root, window, clock, platform, root.RootElement.ByClass("outline-toggle"));
        Assert.Empty(root.RootElement.CollectByClass("outline-overlay"));
        window.Resize(new Size(1000, 760), 1);
        Pump(root, clock, platform, 12);
        Assert.True(root.RootElement.CollectByClass("outline-overlay").Count == 1, "narrow resize should move the open outline into the overlay");
        window.Resize(new Size(1440, 900), 1);
        Pump(root, clock, platform, 12);
        Assert.Empty(root.RootElement.CollectByClass("outline-overlay"));
    }
}
