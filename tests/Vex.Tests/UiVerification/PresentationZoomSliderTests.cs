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
public sealed class PresentationZoomSliderTests : IDisposable
{
    private sealed class Probe(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new PresentationBar { Vm = vm };
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public PresentationZoomSliderTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-deck-zoom", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        _lifetimeSession?.Dispose();
        _lifetimeSession = null;
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DeckZoomCleanup] {error}", error);
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, HeadlessPlatform Platform, ManualUIClock Clock) Mount()
    {
        var vm = CreateViewModel();
        vm.I18n.SetCulture("zh-CN");
        vm.ThemeService.Set("light");
        vm.NewDocument();
        vm.SetMarkdown("# 第一章\n\n内容甲。\n\n## 第一节\n\n细节乙。\n\n# 第二章\n\n内容丙。\n");
        vm.StartPresentation();
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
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
        _lifetimeSession = lifetime.Attach(new Probe(vm), []);
        Pump(platform, clock, 16);
        return (root!, vm, window, platform, clock);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static List<Element> Slider(UIRoot root) => root.RootElement.CollectByClass("deck-range");

    private static string Min(Element slider) => slider.GetAttribute("aria-valuemin") ?? string.Empty;
    private static string Max(Element slider) => slider.GetAttribute("aria-valuemax") ?? string.Empty;
    private static string Now(Element slider) => slider.GetAttribute("aria-valuenow") ?? string.Empty;

    private static double NowOf(Element slider) =>
        double.Parse(Now(slider), System.Globalization.CultureInfo.InvariantCulture);

    private static void Activate(Element element, HeadlessWindow window, ManualUIClock clock)
    {
        element.Focus();
        window.TypeKey(PhysicalKey.Space);
        clock.Advance(TimeSpan.FromMilliseconds(16));
    }

    [Fact]
    public void ContentMode_SliderStaysWithin100To250()
    {
        var (root, _, _, _, _) = Mount();
        var slider = Assert.Single(Slider(root));
        Assert.Equal("100", Min(slider));
        Assert.Equal("250", Max(slider));
        Assert.Equal("150", Now(slider));
        Assert.Equal("演示字号", slider.AriaLabel);
    }

    [Fact]
    public void MapMode_SliderOpensTo15To300AndClamps()
    {
        var (root, vm, window, platform, clock) = Mount();
        var showMap = Assert.Single(root.RootElement.CollectByClass("deck-show-map"));
        Activate(showMap, window, clock);
        Pump(platform, clock, 16);

        var slider = Assert.Single(Slider(root));
        Assert.Equal("15", Min(slider));
        Assert.Equal("300", Max(slider));
        Assert.Equal("导图缩放", slider.AriaLabel);

        vm.SetPresentationMapZoom(300);
        Pump(platform, clock, 8);
        Assert.InRange(vm.MapZoom, 299.99, 300.01);
        Assert.InRange(NowOf(slider), 299.9, 300.1);

        vm.SetPresentationMapZoom(400);
        Pump(platform, clock, 8);
        Assert.InRange(vm.MapZoom, 299.99, 300.01);
        Assert.InRange(NowOf(slider), 299.9, 300.1);

        vm.SetPresentationMapZoom(10);
        Pump(platform, clock, 8);
        Assert.InRange(vm.MapZoom, 14.99, 15.01);
        Assert.InRange(NowOf(slider), 14.9, 15.1);
    }

    [Fact]
    public void ModeSwitch_BackToContentRestoresBoundsAndPresentationIndexResetsMode()
    {
        var (root, vm, window, platform, clock) = Mount();
        var showMap = Assert.Single(root.RootElement.CollectByClass("deck-show-map"));
        Activate(showMap, window, clock);
        Pump(platform, clock, 16);
        vm.SetPresentationMapZoom(240);

        var contentMode = root.RootElement.CollectByClass("deck-mode").First();
        Activate(contentMode, window, clock);
        Pump(platform, clock, 8);
        var slider = Assert.Single(Slider(root));
        Assert.Equal("100", Min(slider));
        Assert.Equal("250", Max(slider));
        Assert.Equal("150", Now(slider));
        Assert.False(vm.PresentationMapMode);

        vm.NextSection();
        Pump(platform, clock, 8);
        Assert.False(vm.PresentationMapMode);
    }
}
