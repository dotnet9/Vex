using System;
using System.IO;
using AwA.Arc;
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
public sealed class SaveDetailsPanelTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public SaveDetailsPanelTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-save-details-");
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

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount()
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
    public void DocumentClickOpensPanelWithDirtyStatusAndCloses()
    {
        var (root, vm, window, clock, platform) = Mount();
        vm.SetMarkdown("草稿内容");
        Pump(root, clock, platform);

        LeftClick(window, Center(root.RootElement.ByClass("tb-document")));
        Pump(root, clock, platform);
        var panel = root.RootElement.ByClass("save-details");
        Assert.Contains("文档与保存状态", panel.TextContent);
        Assert.Contains("有未保存修改", panel.TextContent);
        Assert.Contains("尚未保存", panel.TextContent);

        LeftClick(window, Center(root.RootElement.ByClass("save-details-close")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("save-details"));
    }

    [Fact]
    public void OpenedDocumentShowsSavedStatusAndLocation()
    {
        var (root, vm, window, clock, platform) = Mount();
        var path = Path.Combine(_directory.FullName, "已保存.md");
        File.WriteAllText(path, "已保存正文");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        Pump(root, clock, platform);

        LeftClick(window, Center(root.RootElement.ByClass("tb-document")));
        Pump(root, clock, platform);
        var panel = root.RootElement.ByClass("save-details");
        Assert.Contains("已保存.md", panel.TextContent);
        Assert.Contains(_directory.Name + "/已保存.md", panel.TextContent);
        Assert.Contains("已保存", panel.TextContent);
        Assert.DoesNotContain("尚未保存到磁盘", panel.TextContent);
    }
}
