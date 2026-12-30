using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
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
    public void OutlinePopulatesAfterRealOpenPath()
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
            File.WriteAllText(path, "\uFEFF" + string.Join("\r\n", lines) + "\r\n" + padding);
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
            vm.OpenPathAsync(path).GetAwaiter().GetResult();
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
            var toggle = root!.RootElement.ByClass("outline-toggle");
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

    [Fact]
    public void MarkdownPipelineHighlightsCodeAndLoadsRelativeImages()
    {
        var directory = Directory.CreateTempSubdirectory("vex-render-");
        try
        {
            var imageBytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAFAAAAAoCAIAAADmAupWAAAATElEQVR4nO3PQQ0AIBDAMETxxL8VbCCDZNdkAtZ19xnV+n4ADAwMDAwMPCbgesD1gOsB1wOuB1wPuB5wPeB6wPWA6wHXA64HXA+43gOQuMBx6j3ukgAAAABJRU5ErkJggg==");
            File.WriteAllBytes(Path.Combine(directory.FullName, "red.png"), imageBytes);
            var markdown = "段落文字。\r\n\r\n![](red.png)\r\n\r\n```js\r\nconst value = 42;\r\n// 注释\r\nfunction greet(name) { return \"hi \" + name; }\r\n```\r\n";
            var documentPath = Path.Combine(directory.FullName, "doc.md");
            File.WriteAllText(documentPath, markdown);
            var pipeline = new DocumentMarkdownPipeline();
            pipeline.Update(documentPath);
            var diagnostics = new List<string>();
            pipeline.Services.Diagnostic += entry => diagnostics.Add(entry.ToString());
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(800, 600) });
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
            using var session = lifetime.Attach(new RenderProbe(markdown, pipeline), []);
            for (var i = 0; i < 40; i++)
            {
                System.Threading.Thread.Sleep(50);
                for (var frame = 0; frame < 4; frame++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            Assert.NotNull(window.Framebuffer);
            if (Environment.GetEnvironmentVariable("VEX_PROBE_SNAPSHOT") is { Length: > 0 } snapshot)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(snapshot)!);
                PngCodec.Save(window.Framebuffer, snapshot);
            }
            var red = 0;
            var blue = 0;
            var width = window.Framebuffer.Width;
            var height = window.Framebuffer.Height;
            for (var y = 0; y < height; y++)
            {
                var row = window.Framebuffer.GetRow(y);
                for (var x = 0; x < width; x++)
                {
                    var r = row[x * 4];
                    var g = row[x * 4 + 1];
                    var b = row[x * 4 + 2];
                    if (r > 180 && g < 90 && b < 90) red++;
                    if (b > 110 && b > r + 30 && b > g + 30) blue++;
                }
            }
            Assert.True(red > 300, $"image pixels={red} blue={blue} diagnostics={string.Join(" | ", diagnostics.Take(6))}");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private sealed class RenderProbe(string markdown, DocumentMarkdownPipeline pipeline) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new Div
            {
                Style = "width:100%;height:100%;display:flex;flex-direction:row;background-color:#ffffff;",
                Children =
                {
                    new Div
                    {
                        Style = "flex:1;height:100%;background-color:#ffffff;padding:20px;",
                        Children =
                        {
                            new AwA.Arc.Markdown
                            {
                                Text = markdown,
                                Services = pipeline.Services,
                                ImageBaseUri = pipeline.ImageBaseUri,
                                FontSize = 15,
                                LineHeight = 24,
                            },
                        },
                    },
                },
            };
        }
    }
}
