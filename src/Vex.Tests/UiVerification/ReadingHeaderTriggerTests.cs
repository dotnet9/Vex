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
public sealed class ReadingHeaderTriggerTests
{
    private const string Sample = "# 触发钮探针\n\n正文段落。\n";

    [Theory]
    [InlineData("source-render")]
    [InlineData("three")]
    public void MultiView_ReadingHeaderExposesTypographyTrigger(string layout)
    {
        var harness = Mount();
        try
        {
            var window = harness.Window;
            var root = harness.Root;
            var vm = harness.Vm;
            void Pump()
            {
                harness.Clock.Advance(harness.Platform.FrameInterval);
                harness.Platform.RunFrame();
            }
            vm.SetMarkdown(Sample);
            vm.SetLayout(layout);
            Assert.True(SpinUntil(root, Pump, () => root.RootElement.CollectByClass("preview-pane").Count > 0), layout);
            var tools = root.RootElement.CollectByClass("preview-tools");
            Assert.NotEmpty(tools);
            var trigger = tools[0].CollectByClass("type-trigger");
            Assert.NotEmpty(trigger);

            Click(window, Pump, trigger[0]);
            Assert.True(SpinUntil(root, Pump, () => root.RootElement.CollectByClass("type-card").Count > 0), "gallery");
        }
        finally
        {
            harness.Session.Dispose();
            harness.Renderer.Dispose();
            harness.Window.Dispose();
        }
    }

    [Fact]
    public void SingleView_ReadHasNoReadingHeaderTools()
    {
        var harness = Mount();
        try
        {
            var root = harness.Root;
            var vm = harness.Vm;
            void Pump()
            {
                harness.Clock.Advance(harness.Platform.FrameInterval);
                harness.Platform.RunFrame();
            }
            vm.SetMarkdown(Sample);
            vm.SetLayout("read");
            Assert.True(SpinUntil(root, Pump, () => root.RootElement.CollectByClass("preview-pane").Count > 0), "read");
            Assert.Empty(root.RootElement.CollectByClass("preview-tools"));
        }
        finally
        {
            harness.Session.Dispose();
            harness.Renderer.Dispose();
            harness.Window.Dispose();
        }
    }

    private static bool SpinUntil(UIRoot root, Action pump, Func<bool> condition)
    {
        return SpinWait.SpinUntil(() =>
        {
            pump();
            return condition();
        }, TimeSpan.FromSeconds(7));
    }

    private static void Click(HeadlessWindow window, Action pump, Element element)
    {
        var rect = element.GetBoundingClientRect();
        var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        pump();
    }

    private static Harness Mount()
    {
        var directory = Directory.CreateTempSubdirectory("vex-reader-trigger-");
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        theme.Set("light");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var filePath = Path.Combine(directory.FullName, "触发钮.md");
        store.SaveAsync(filePath, Sample).GetAwaiter().GetResult();
        vm.SetTypography("Simple");
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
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
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
        var session = lifetime.Attach(new Preview(vm, templates), []);
        return new Harness(window, root!, vm, platform, clock, directory, renderer, session);
    }

    private sealed record Harness(
        HeadlessWindow Window,
        UIRoot Root,
        WorkbenchViewModel Vm,
        HeadlessPlatform Platform,
        ManualUIClock Clock,
        DirectoryInfo Directory,
        SoftwareRenderBackend Renderer,
        IDisposable Session);

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }
}
