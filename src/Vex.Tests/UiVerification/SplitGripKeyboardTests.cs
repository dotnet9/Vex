using System;
using System.IO;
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
public sealed class SplitGripKeyboardTests : IDisposable
{
    private const string Sample = "# 计划\n\n甲乙丙丁正文段落。\n\n## 背景\n\n戊己庚辛壬癸。\n";

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public SplitGripKeyboardTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-split-grip", Guid.NewGuid().ToString("N"));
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
            CodeWF.Toolkit.Logging.Logger.Warn($"[SplitGripCleanup] {error}", error);
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, HeadlessPlatform Platform, ManualUIClock Clock) Mount()
    {
        var vm = CreateViewModel();
        vm.ThemeService.Set("light");
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_workspaceRoot, "templates"));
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
        _lifetimeSession = lifetime.Attach(new Probe(vm, templates), []);
        vm.SetMarkdown(Sample);
        vm.SetLayout("source-render");
        Pump(platform, clock, 12);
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

    private static Element? FindSlot(Element element, string slot)
    {
        if (element.GetAttribute("data-slot") == slot) return element;
        foreach (var child in element.Children)
        {
            if (FindSlot(child, slot) is { } found) return found;
        }
        return null;
    }

    private static string Now(Element? grip) => grip?.GetAttribute("aria-valuenow") ?? string.Empty;

    [Fact]
    public void FocusedGrip_KeyboardAdjustsRatioAndPersists()
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { ViewSplitRatios = null });
        var (root, vm, window, platform, clock) = Mount();
        var grip = FindSlot(root.RootElement, "arc-resizable-handle");
        Assert.NotNull(grip);
        Assert.Equal("50", Now(grip));

        Assert.NotSame(grip, root.FocusManager.FocusedElement);
        Assert.True(root.FocusManager.Focus(grip!));
        Assert.Same(grip, root.FocusManager.FocusedElement);

        window.TypeKey(PhysicalKey.End);
        Pump(platform, clock, 6);
        Assert.Equal("78", Now(grip));

        window.TypeKey(PhysicalKey.Home);
        Pump(platform, clock, 6);
        Assert.Equal("22", Now(grip));

        window.TypeKey(PhysicalKey.ArrowRight, KeyModifiers.Control);
        Pump(platform, clock, 6);
        Assert.Equal("32", Now(grip));

        window.TypeKey(PhysicalKey.ArrowRight);
        Pump(platform, clock, 6);
        Assert.Equal("34", Now(grip));

        window.TypeKey(PhysicalKey.ArrowLeft, KeyModifiers.Control);
        Pump(platform, clock, 6);
        Assert.Equal("24", Now(grip));

        vm.SplitRatios.Flush();
        Assert.Equal(0.24, new SplitRatioService().InitialFor("source-render", 0.5), 5);
    }

    [Fact]
    public void GripRatio_RestoresFromSettingsAndIgnoresNonAdjustKeys()
    {
        var prep = new SplitRatioService();
        prep.Save("source-render", 0.62);
        prep.Flush();

        var (root, _, window, platform, clock) = Mount();
        var grip = FindSlot(root.RootElement, "arc-resizable-handle");
        Assert.NotNull(grip);
        Assert.Equal("62", Now(grip));

        root.FocusManager.Focus(grip!);
        Pump(platform, clock, 4);
        window.TypeKey(PhysicalKey.KeyA);
        Pump(platform, clock, 6);
        Assert.Equal("62", Now(grip));

        window.TypeKey(PhysicalKey.ArrowDown, KeyModifiers.Control);
        Pump(platform, clock, 6);
        Assert.Equal("62", Now(grip));
    }
}
