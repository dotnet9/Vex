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
public sealed class ExportErrorDialogTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public ExportErrorDialogTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-export-error-");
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
        clock.Advance(platform.FrameInterval);
        platform.RunFrame();
        for (var i = 0; i < 12 && root.NeedsFrame; i++)
        {
            root.RunFrame();
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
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

    private void ExportViaMenu(UIRoot root, WorkbenchViewModel vm, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, string target)
    {
        platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(target));
        LeftClick(window, Center(root.RootElement.CollectByClass("tb-menuitem")[0]));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("file-export")));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("export-md")));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return root.RootElement.CollectByClass("detail-box").Count > 0;
        }, TimeSpan.FromSeconds(10)), "export error dialog missing, status=" + vm.StatusText
            + ", overlays=" + root.RootElement.CollectByClass("overlay-layer").Count
            + ", dialogs=" + root.RootElement.CollectByClass("app-dialog").Count
            + ", exportStates=" + root.RootElement.CollectByClass("detail-box").Count
            + ", needsFrame=" + root.NeedsFrame);
    }

    [Fact]
    public void ExportFailureOpensDetailDialogWithExpandAndCopy()
    {
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n正文内容");
        var target = Path.Combine(_directory.FullName, "locked.md");
        File.WriteAllText(target, "occupied");
        File.SetAttributes(target, FileAttributes.ReadOnly);

        ExportViaMenu(root, vm, window, clock, platform, target);
        Assert.Contains(string.Format(vm.T(Lang.WorkbenchView.ExportFailedTitleFormat), "MD"), root.RootElement.ByClass("dlg-title").TextContent);
        Assert.Contains(string.Format(vm.T(Lang.WorkbenchView.ExportFailedMessageFormat), "locked.md"), root.RootElement.ByClass("dlg-msg").TextContent);

        Assert.Empty(root.RootElement.CollectByClass("err-detail"));
        LeftClick(window, Center(root.RootElement.ByClass("toggle-label")));
        Pump(root, clock, platform);
        var detail = root.RootElement.ByClass("err-detail").TextContent;
        Assert.Contains("UnauthorizedAccessException", detail);
        Assert.Contains("at", detail);

        LeftClick(window, Center(root.RootElement.ByClass("dlg-btn")));
        Pump(root, clock, platform);
        Assert.Contains(detail, platform.HeadlessClipboard.Text);

        var buttons = root.RootElement.CollectByClass("dlg-btn");
        LeftClick(window, Center(buttons[buttons.Count - 1]));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("detail-box"));
    }

    [Fact]
    public void ExportFailureKeepsDocumentIntact()
    {
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n正文内容");
        var target = Path.Combine(_directory.FullName, "locked.md");
        File.WriteAllText(target, "occupied");
        File.SetAttributes(target, FileAttributes.ReadOnly);

        ExportViaMenu(root, vm, window, clock, platform, target);
        Assert.Equal("# 标题\n\n正文内容", vm.Markdown);
        var retry = Path.Combine(_directory.FullName, "retried.md");
        platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(retry));
        LeftClick(window, Center(root.RootElement.ByClass("export-retry")));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return File.Exists(retry) && root.RootElement.CollectByClass("detail-box").Count == 0;
        }, TimeSpan.FromSeconds(5)));
        Assert.Equal(vm.Markdown, File.ReadAllText(retry));
        Assert.Equal("occupied", File.ReadAllText(target));
    }
}
