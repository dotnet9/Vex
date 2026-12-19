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
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class OutlineOpenPathProbeTests
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    [Fact]
    public async Task OutlinePopulatesAfterRealOpenPath()
    {
        var directory = Directory.CreateTempSubdirectory("vex-outline-");
        try
        {
            var lines = new[]
            {
                "---",
                "title: 探针文章",
                "date: 2026-12-19",
                "---",
                "",
                "# 主标题",
                "",
                "正文。",
                "",
                "## 第一节",
                "",
                "内容",
                "",
                "## 第二节",
                "",
                "结尾"
            };
            var padding = string.Concat(Enumerable.Repeat("填充段落，用于让文件读取走异步路径。\r\n", 250000));
            var path = Path.Combine(directory.FullName, "probe.md");
            await File.WriteAllTextAsync(path, "\uFEFF" + string.Join("\r\n", lines) + "\r\n" + padding);
            var vm = new WorkbenchViewModel(
                new DocumentStore(),
                new FileTreeService(new DocumentStore()),
                new Vex.Services.I18nService(),
                new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
                new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
                new ThemeService(),
                new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var extracted = Vex.Core.Outline.OutlineService.Extract(File.ReadAllText(path));
            Assert.Equal(3, extracted.Count);
            await vm.OpenPathAsync(path);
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
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.Equal(3, vm.OutlineItems.Count);
            Assert.True(vm.OutlineRows.Length >= 3, $"rows={vm.OutlineRows.Length}");
            var toggle = root.RootElement.ByClass("outline-toggle");
            Assert.True(toggle is not null, "outline toggle missing");
            var bounds = toggle.BoundingRect;
            var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.True(root!.RootElement.ByClass("outline-pane") is not null, "outline pane not mounted");
            Assert.True(root.RootElement.CollectByClass("outline-row").Count >= 3, $"ui rows={root.RootElement.CollectByClass("outline-row").Count}");
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
