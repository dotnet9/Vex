using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Text.Testing;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class SelectionMirrorSpikeTests : IDisposable
{
    private const string Sample = "# 选区尖峰\n\n带**加粗**与[链接](https://example.com)的富段落。\n\n第二段纯文本收尾。\n";

    private readonly string _root;

    public SelectionMirrorSpikeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-selection-spike", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[SelectionMirrorSpike] {error.Message}");
        }
    }

    private static (UIRoot Root, Markdown Markdown) MountMarkdown()
    {
        var renderPipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            renderPipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        renderPipeline.SetViewport(new Size(1180, 760), 1);
        var root = new UIRoot { Pipeline = renderPipeline };
        using var documentPipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var markdown = new Markdown { Text = Sample, FontSize = 16, Services = documentPipeline.Services };
        root.Mount(markdown);
        PumpAll(root);
        return (root, markdown);
    }

    private static void PumpAll(UIRoot root)
    {
        for (var i = 0; i < 12; i++)
        {
            root.RunFrame();
        }
    }

    [Fact]
    public void Spike_ApiSurfaceAndTextPointConstruction()
    {
        var (_, markdown) = MountMarkdown();
        var view = markdown.View;
        Assert.NotNull(view);

        foreach (var pair in new (string, Type?)[] { ("controller", view!.SelectionController?.GetType()), ("model", view.Selection?.GetType()) })
        {
            if (pair.Item2 is null) continue;
            foreach (var method in pair.Item2.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (method.DeclaringType == typeof(object)) continue;
                var parameters = string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name));
                Console.WriteLine($"[API] {pair.Item1}.{method.Name}({parameters})");
            }
        }

        var viewAssembly = view!.GetType().Assembly;
        var textPointType = viewAssembly.GetTypes().FirstOrDefault(type => type.Name == "TextPoint");
        Console.WriteLine("[API] TextPoint type: " + textPointType?.FullName + " ctors: " +
            string.Join(" | ", (textPointType?.GetConstructors() ?? []).Select(ctor =>
                string.Join(", ", ctor.GetParameters().Select(p => p.ParameterType.Name)))));

        Assert.NotNull(view.Selection);
        Assert.NotNull(view.SelectionController);
        Assert.NotNull(textPointType);
    }

    private sealed class PlainProbe(Markdown markdown) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = markdown;
        }
    }

    [Fact]
    public void Spike_NativeDragSelectionOnSingleView()
    {
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        using var documentPipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var markdown = new Markdown
        {
            Text = "# 选区尖峰\n\n带**加粗**与[链接](https://example.com)的富段落。\n\n| 层 | 约束 |\n| --- | --- |\n| Core | 零 UI |\n\n尾段收束文本。",
            FontSize = 16,
            Services = documentPipeline.Services,
        };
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
        using var session = lifetime.Attach(new PlainProbe(markdown), []);
        for (var i = 0; i < 12; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
        var view = markdown.View;
        Assert.NotNull(view);

        var body = root!.RootElement.Children[0];
        var rect = body.GetBoundingClientRect();
        void Drag(float x1, float y1, float x2, float y2)
        {
            void Send(RawPointerEventType type, Point point, PointerButtons pressed)
            {
                window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, PointerButtons.Left, pressed, KeyModifiers.None, TimeSpan.Zero));
            }
            Send(RawPointerEventType.Down, new Point(x1, y1), PointerButtons.Left);
            for (var step = 1; step <= 6; step++)
            {
                Send(RawPointerEventType.Move, new Point(x1 + (x2 - x1) * step / 6f, y1 + (y2 - y1) * step / 6f), PointerButtons.Left);
                for (var f = 0; f < 3; f++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            Send(RawPointerEventType.Up, new Point(x2, y2), PointerButtons.None);
            for (var f = 0; f < 6; f++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
        }

        Drag(rect.X + 10, rect.Y + rect.Height * 0.35f, rect.X + rect.Width - 10, rect.Y + rect.Height * 0.8f);
        Console.WriteLine($"[NATIVE] empty={view!.Selection.IsEmpty}");
        if (!view.Selection.IsEmpty)
        {
            var range = view.Selection.Range;
            if (range is { } bounds) Console.WriteLine($"[NATIVE] range seg {bounds.Start.Segment}@{bounds.Start.Offset} -> {bounds.End.Segment}@{bounds.End.Offset}");
            try
            {
                var text = view.SelectionController.GetSelectedText();
                Console.WriteLine($"[NATIVE] selected='{text}'");
            }
            catch (Exception error)
            {
                Console.WriteLine($"[NATIVE] GetSelectedText failed: {error.Message}");
            }
        }
        Assert.False(view.Selection.IsEmpty, "单实例原生拖选未产生选区");
    }

    [Fact]
    public void Spike_FullBlockSetProducesSegmentRange()
    {
        var (root, markdown) = MountMarkdown();
        var view = markdown.View;
        Assert.NotNull(view);
        Assert.NotNull(view!.Snapshot);

        var blocks = view.Snapshot!.Blocks.ToArray();
        Assert.True(blocks.Length >= 2, $"blocks={blocks.Length}");
        var first = blocks[0];
        var last = blocks[^1];
        var firstSegments = BlockText.Segments(first, ((ISelectionHost)view).Plugins);
        var lastSegments = BlockText.Segments(last, ((ISelectionHost)view).Plugins);
        Console.WriteLine($"[SET] blocks={blocks.Length} firstSegs={firstSegments.Count} lastSegs={lastSegments.Count}");

        var start = new TextPoint(0, first.Key, 0, 0);
        var end = new TextPoint(0, last.Key, lastSegments.Count - 1, int.MaxValue);
        view.Selection!.Set(start, end);
        PumpAll(root);

        Assert.False(view.Selection.IsEmpty, "Set 后选区为空");
        var range = view.Selection.Range;
        if (range is { } bounds)
        {
            Console.WriteLine($"[SET] range start seg={bounds.Start.Segment} off={bounds.Start.Offset} end seg={bounds.End.Segment} off={bounds.End.Offset}");
        }

        foreach (var segment in ((ISelectionHost)view).RealizedSegments())
        {
            var intersection = view.Selection.GetSegmentRange(segment.Key, segment.Text.Length);
            Console.WriteLine($"[SET] segment key={segment.Key} text='{segment.Text[..Math.Min(12, segment.Text.Length)]}' range={(intersection is null ? "null" : intersection.Value.Start + ".." + intersection.Value.End)}");
            Assert.NotNull(intersection);
        }

        view.Selection.Clear();
        PumpAll(root);
        Assert.True(view.Selection.IsEmpty);
        Assert.Null(((ISelectionHost)view).RealizedSegments()
            .Select(segment => view.Selection.GetSegmentRange(segment.Key, segment.Text.Length))
            .FirstOrDefault(result => result is not null));
    }
}
