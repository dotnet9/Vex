using System;
using System.Text;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class TocClickScrollTests : IDisposable
{
    private readonly string _root;

    public TocClickScrollTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-toc-scroll-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private static string BuildDocument()
    {
        var builder = new StringBuilder("[TOC]\n\n# 开篇\n\n");
        for (var i = 0; i < 40; i++)
        {
            builder.Append($"第{i}段填充文本，用于撑起文档高度，让深处标题远离视口顶部。\n\n");
        }
        builder.Append("## 深处标题\n\n");
        for (var i = 0; i < 20; i++)
        {
            builder.Append($"深处第{i}段文本，验证跳转后滚动位置保持稳定。\n\n");
        }
        return builder.ToString();
    }

    private sealed class ScrollPane(Markdown markdown) : Component
    {
        protected override Node Build()
        {
            return new Div
            {
                Style = "height:420px;width:800px;overflow-y:auto;",
                Children = [markdown],
            };
        }
    }

    private sealed class Host(Markdown markdown) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new ScrollPane(markdown);
        }
    }

    private static Element? FindByLabel(Element element, string label)
    {
        if (element.GetAttribute("aria-label") == label)
        {
            return element;
        }
        foreach (var child in element.Children)
        {
            var found = FindByLabel(child, label);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    [Fact]
    public void TocEntryClick_ScrollsToTarget_AndStaysForSixtyFrames()
    {
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(900, 640) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        using var documentPipeline = new DocumentMarkdownPipeline();
        var markdown = new Markdown
        {
            Text = BuildDocument(),
            FontSize = 15,
            Services = documentPipeline.Services,
            OnReady = md => documentPipeline.AttachView(md.View),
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
        using var session = lifetime.Attach(new Host(markdown), []);
        for (var i = 0; i < 12; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
        }

        var view = markdown.View;
        Assert.NotNull(view);
        var hostElement = ((ISelectionHost)view!).HostElement;
        Assert.NotNull(hostElement);
        var scroll = hostElement!.GetScrollContainer();
        Assert.NotNull(scroll);
        Assert.True(view!.GetOutline().Count >= 2, "outline should contain headings for toc entries");

        var entry = FindByLabel(root!.RootElement, "深处标题");
        Assert.NotNull(entry);
        var rect = entry!.GetBoundingClientRect();
        var press = new Point(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, press, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, press, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        for (var i = 0; i < 3; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
        }

        var landed = scroll!.OffsetY;
        Assert.True(landed > 100, $"toc click should scroll deep into the document, offsetY={landed}");

        for (var i = 0; i < 60; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
        }

        Assert.True(scroll.OffsetY > 100, $"scroll position must not fall back to the toc top after focus reveal, landed={landed} final={scroll.OffsetY}");
        Assert.True(Math.Abs(scroll.OffsetY - landed) < 4, $"scroll position must stay stable, landed={landed} final={scroll.OffsetY}");
    }
}
