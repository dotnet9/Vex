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
public sealed class WindowChromeTests
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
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

    [Fact]
    public void MainWindowOptions_UseExtendClientArea()
    {
        var options = AppWindowFactory.CreateMainOptions(string.Empty);
        Assert.Equal(WindowDecorations.ExtendClientArea, options.Decorations);
    }

    [Fact]
    public void TitleBarDragWiring_LivesOnBarRootAndKeepsNativeRegionsOut()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        var markup = File.ReadAllText(Path.Combine(root, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "TitleBar.awaui"));
        var code = File.ReadAllText(Path.Combine(root, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "TitleBar.awaui.cs"));
        Assert.Contains("@onpointerdown=\"OnDragPointerDown\"", markup, StringComparison.Ordinal);
        Assert.Contains("@onpointermove=\"OnDragPointerMove\"", markup, StringComparison.Ordinal);
        Assert.Contains("@onpointerup=\"OnDragPointerUp\"", markup, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"OnBarClick\"", markup, StringComparison.Ordinal);
        Assert.DoesNotContain("@ondblclick", markup, StringComparison.Ordinal);
        Assert.DoesNotContain("data-window-region", markup, StringComparison.Ordinal);
        Assert.Contains("SetPointerCapture", code, StringComparison.Ordinal);
        Assert.Contains("_dragWindow.Position", code, StringComparison.Ordinal);
        Assert.Contains("e.ClickCount < 2", code, StringComparison.Ordinal);
        Assert.Contains("window.GetPlacement()", code, StringComparison.Ordinal);
        Assert.DoesNotContain("BeginDragMove", code, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadingWheelWiring_OverridesNativePathWithBodyGuard()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        var markup = File.ReadAllText(Path.Combine(root, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "PreviewPane.awaui"));
        var code = File.ReadAllText(Path.Combine(root, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", "PreviewPane.awaui.cs"));
        Assert.Contains("@onwheel=\"OnPreviewWheel\"", markup, StringComparison.Ordinal);
        Assert.Contains("InPreviewBody(e.Target)", code, StringComparison.Ordinal);
        Assert.Contains("float.IsFinite", code, StringComparison.Ordinal);
        Assert.Contains("e.PreventDefault()", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Escape_CollapsesOutline_OtherKeysDoNot()
    {
        var directory = Directory.CreateTempSubdirectory("vex-chrome-esc-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
            vm.SetMarkdown("# 标题一\n\n正文。\n\n## 标题二\n\n更多正文。");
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
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            void Pump(int frames = 6)
            {
                for (var i = 0; i < frames; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            void Click(Element element)
            {
                var bounds = element.BoundingRect;
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            Pump(10);
            Click(root!.RootElement.ByClass("outline-toggle"));
            Pump();
            Assert.True(root.RootElement.CollectByClass("outline-pane").Count > 0, "outline opens from the toggle");

            window.TypeKey(PhysicalKey.Escape);
            Pump();
            Assert.Empty(root.RootElement.CollectByClass("outline-pane"));

            Click(root.RootElement.ByClass("outline-toggle"));
            Pump();
            Assert.True(root.RootElement.CollectByClass("outline-pane").Count > 0);
            window.TypeKey(PhysicalKey.KeyX);
            Pump();
            Assert.True(root.RootElement.CollectByClass("outline-pane").Count > 0, "Unrelated keys must not collapse the outline");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void FindMatchChange_DoesNotThrowInPreview()
    {
        var directory = Directory.CreateTempSubdirectory("vex-chrome-find-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
            vm.SetMarkdown("# 标题\n\n正文包含目标词。\n\n目标词再次出现。");
            vm.SetLayout("read");
            vm.OpenFind(false);
            vm.UpdateFindQuery("目标词");
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    host.Root.Clock = clock;
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            vm.StepFind(false);
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.True(vm.CurrentMatch is not null);
            Assert.True(vm.FindMatches.Count >= 2);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void WorkbenchWindowOptions_UseExtendClientArea()
    {
        Assert.Equal(WindowDecorations.ExtendClientArea, AppWindowFactory.CreateWorkbenchOptions(string.Empty).Decorations);
    }

    [Fact]
    public void MenuGestureLabels_FollowPlatform()
    {
        var directory = Directory.CreateTempSubdirectory("vex-chrome-gesture-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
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
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            void Pump(int frames = 6)
            {
                for (var i = 0; i < frames; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            void Click(Element element)
            {
                var bounds = element.BoundingRect;
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            TitleBar.MacOSPlatform = true;
            TitleBar.WindowsChromeOverride = true;
            try
            {
                Pump(10);
                Click(root!.RootElement.CollectByClass("tb-menuitem")[0]);
                Pump();
                Assert.Equal("⌘N", root.RootElement.CollectByClass("tb-gesture")[0].TextContent);
                Assert.Equal("⌘W", root.RootElement.CollectByClass("tb-gesture").Last().TextContent);

                TitleBar.MacOSPlatform = null;
                Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                Pump();
                Assert.Equal("Ctrl+N", root.RootElement.CollectByClass("tb-gesture")[0].TextContent);
                Assert.Equal("Ctrl+W", root.RootElement.CollectByClass("tb-gesture").Last().TextContent);
            }
            finally
            {
                TitleBar.MacOSPlatform = null;
                TitleBar.WindowsChromeOverride = false;
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void CornerHitResolver_MapsCornersAndDefaultsElsewhere()
    {
        Assert.Equal(WindowHitTestKind.ResizeNorthWest, CornerHitResolver.Resolve(4, 4, 1440, 900));
        Assert.Equal(WindowHitTestKind.ResizeNorthEast, CornerHitResolver.Resolve(1436, 4, 1440, 900));
        Assert.Equal(WindowHitTestKind.ResizeSouthWest, CornerHitResolver.Resolve(4, 896, 1440, 900));
        Assert.Equal(WindowHitTestKind.ResizeSouthEast, CornerHitResolver.Resolve(1436, 896, 1440, 900));
        Assert.Equal(WindowHitTestKind.Default, CornerHitResolver.Resolve(720, 4, 1440, 900));
        Assert.Equal(WindowHitTestKind.Default, CornerHitResolver.Resolve(4, 450, 1440, 900));
        Assert.Equal(WindowHitTestKind.Default, CornerHitResolver.Resolve(720, 450, 1440, 900));
        Assert.Equal(WindowHitTestKind.Default, CornerHitResolver.Resolve(20, 20, 1440, 900));
    }

    [Fact]
    public void DisabledButtonStyle_HasNoDashedBorder()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        var css = File.ReadAllText(Path.Combine(root, "src", "Vex", "Styles", "chrome.css"));
        Assert.DoesNotContain("border-style:dashed", css);
        Assert.Contains(".ws-root .aw-button:disabled", css);
    }

    [Fact]
    public void WindowChromeWiring_DoesNotReenterHitTestChain()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        var source = File.ReadAllText(Path.Combine(root, "src", "Vex", "AppWindowFactory.cs"));
        Assert.DoesNotContain("HitTestWindowRegion", source);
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
