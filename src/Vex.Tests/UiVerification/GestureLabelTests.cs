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
public sealed class GestureLabelTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public GestureLabelTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-gesture-");
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private WorkbenchViewModel CreateViewModel()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.SetLayout("instant");
        return vm;
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessPlatform Platform, ManualUIClock Clock) Mount(string layout)
    {
        _session?.Dispose();
        var vm = CreateViewModel();
        vm.SetLayout(layout);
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
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        _session = lifetime.Attach(new Probe(vm, templates), []);
        Assert.NotNull(root);
        for (var i = 0; i < 10; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
        return (root!, vm, platform, clock);
    }

    [Fact]
    public void MapViewportHintFollowsPlatformGesture()
    {
        var hint = CreateViewModel().T(Lang.MapPane.MapViewportHint);
        TitleBar.MacOSPlatform = true;
        try
        {
            var (root, _, _, _) = Mount("map");
            Assert.Equal(hint.Replace("Ctrl", "⌘"), root.RootElement.ByClass("map-viewport").GetAttribute("aria-label"));
        }
        finally
        {
            TitleBar.MacOSPlatform = null;
        }
        var (plain, _, _, _) = Mount("map");
        Assert.Equal(hint, plain.RootElement.ByClass("map-viewport").GetAttribute("aria-label"));
    }

    [Fact]
    public void TemplateToastFollowsPlatformGesture()
    {
        var vm = CreateViewModel();
        var center = new TemplateCenterViewModel(vm, new DocumentTemplates(
            Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates")));
        var template = new DocumentTemplate("我的", "示例", "# 正文", new TemplateMetadata(), false);
        center.Select(template);

        TitleBar.MacOSPlatform = true;
        try
        {
            Assert.True(center.Apply());
            Assert.Contains("⌘Z", vm.StatusText);
        }
        finally
        {
            TitleBar.MacOSPlatform = null;
        }

        Assert.True(center.Apply());
        Assert.Contains("Ctrl+Z", vm.StatusText);
    }
}
