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
public sealed class ReadCollapseTests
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

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static void Click(HeadlessWindow window, Element element)
    {
        var bounds = element.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    [Fact]
    public void ReadLayout_CollapsesFileNavOnEnterAndRestoresOnLeave()
    {
        var directory = Directory.CreateTempSubdirectory("vex-read-collapse-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
            vm.NewDocument();
            vm.SetMarkdown("草稿正文");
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
            Pump(platform, clock, 10);
            Assert.NotEmpty(root!.RootElement.CollectByClass("left-column"));
            vm.SetLayout("read");
            Pump(platform, clock, 10);
            Assert.Empty(root.RootElement.CollectByClass("left-column"));
            Click(window, root.RootElement.ByClass("files-toggle"));
            Pump(platform, clock, 10);
            Assert.NotEmpty(root.RootElement.CollectByClass("left-column"));
            vm.SetLayout("source");
            Pump(platform, clock, 10);
            Assert.NotEmpty(root.RootElement.CollectByClass("left-column"));
            vm.SetLayout("read");
            Pump(platform, clock, 10);
            Assert.Empty(root.RootElement.CollectByClass("left-column"));
            var toast = root.RootElement.ByClass("proto-toast-text");
            Assert.NotNull(toast);
            Assert.Equal(vm.T(Lang.WorkbenchView.ToastFileNavCollapsed), toast.TextContent);
            vm.SetLayout("source");
            Pump(platform, clock, 10);
            Assert.NotEmpty(root.RootElement.CollectByClass("left-column"));
            vm.SetLayout("read");
            Pump(platform, clock, 10);
            Assert.Empty(root.RootElement.CollectByClass("left-column"));
            vm.SetLayout("source");
            Pump(platform, clock, 10);
            Assert.NotEmpty(root.RootElement.CollectByClass("left-column"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void WindowDrop_OpensMarkdownAndShowsHoverHint()
    {
        var directory = Directory.CreateTempSubdirectory("vex-drop-open-");
        try
        {
            var dropped = Path.Combine(directory.FullName, "dropped-doc.md");
            File.WriteAllText(dropped, "# 拖入文档\r\n\r\n正文。\r\n");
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
            Pump(platform, clock, 10);
            var data = new DataTransfer { Files = [HeadlessStorageFile.FromTempPath(dropped)] };
            var point = new Point(300, 300);
            var effect = window.SendDragEnter(data, point);
            Assert.Equal(DragDropEffects.Copy, effect);
            Pump(platform, clock, 4);
            Assert.NotEmpty(root!.RootElement.CollectByClass("drop-hint"));
            effect = window.SendDragOver(data, point);
            Assert.Equal(DragDropEffects.Copy, effect);
            Pump(platform, clock, 4);
            Assert.NotEmpty(root.RootElement.CollectByClass("drop-hint"));
            window.SendDragLeave();
            Pump(platform, clock, 6);
            Assert.Empty(root.RootElement.CollectByClass("drop-hint"));
            effect = window.SendDrop(data, point);
            Assert.Equal(DragDropEffects.Copy, effect);
            for (var i = 0; i < 40 && vm.FilePath != dropped; i++)
            {
                System.Threading.Thread.Sleep(20);
                Pump(platform, clock, 2);
            }
            Assert.Equal(dropped, vm.FilePath);
            Assert.Empty(root.RootElement.CollectByClass("drop-hint"));
        }
        finally
        {
            DeleteWithRetry(directory);
        }
    }

    private static void DeleteWithRetry(DirectoryInfo directory)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                directory.Delete(true);
                return;
            }
            catch (IOException) when (attempt < 9)
            {
                System.Threading.Thread.Sleep(200 * (attempt + 1));
            }
            catch (UnauthorizedAccessException) when (attempt < 9)
            {
                System.Threading.Thread.Sleep(200 * (attempt + 1));
            }
        }
    }
}
