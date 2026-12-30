using System;
using System.IO;
using System.Threading;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class ExternalChangeViewTests : IDisposable
{
    private readonly string _root;
    private WorkbenchViewModel? _vm;

    public ExternalChangeViewTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-external-view-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        _vm?.StopWatching();
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return _vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private (UIRoot Root, ManualUIClock Clock, HeadlessPlatform Platform, IDisposable Session) Mount(WorkbenchViewModel vm)
    {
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
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_root, "templates"));
        var session = lifetime.Attach(new Probe(vm, templates), []);
        Pump(clock, platform, 8);
        return (root!, clock, platform, session);
    }

    private static void Pump(ManualUIClock clock, HeadlessPlatform platform, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private void PumpUntil(ManualUIClock clock, HeadlessPlatform platform, UIRoot root, Func<bool> condition, string message)
    {
        for (var i = 0; i < 600; i++)
        {
            if (condition()) return;
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
            Thread.Sleep(5);
        }
        Assert.True(condition(), message);
    }

    [Fact]
    public void CleanBufferSilentlyReloadsExternalChange()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "doc.md");
        File.WriteAllText(path, "基线");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();

        var (root, clock, platform, session) = Mount(vm);
        using var _ = session;

        File.WriteAllText(path, "外部改写");
        EventBus.Default.Publish(new WorkspaceFilesChangedCommand(_root));
        PumpUntil(clock, platform, root, () => vm.Markdown == "外部改写", "净缓冲应在静默重载后收敛到磁盘内容");
        Pump(clock, platform, 4);

        Assert.Equal("外部改写", vm.Markdown);
        Assert.False(vm.HasExternalChanges);
        Assert.Empty(root.RootElement.CollectByClass("review-dialog"));
    }

    [Fact]
    public void DirtyBufferKeepsConflictDialogForChoice()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "dirty.md");
        File.WriteAllText(path, "基线");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        vm.Markdown = "编辑中";

        var (root, clock, platform, session) = Mount(vm);
        using var _ = session;

        File.WriteAllText(path, "外部改写");
        EventBus.Default.Publish(new WorkspaceFilesChangedCommand(_root));
        PumpUntil(clock, platform, root, () => vm.HasExternalChanges && root.RootElement.CollectByClass("review-dialog").Count > 0, "脏缓冲应弹出冲突评审框");

        Assert.True(vm.HasExternalChanges);
        Assert.True(vm.IsDirty);
        Assert.Equal("编辑中", vm.Markdown);
        Assert.NotEmpty(root.RootElement.CollectByClass("review-dialog"));
    }
}
