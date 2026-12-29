using System;
using System.Globalization;
using System.Linq;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Themes;
using Xunit;

namespace Vex.Tests.StreamMarkReview;

[Collection("VexSequential")]
public sealed class TypographyReviewTests : IDisposable
{
    private const string Document = "## 前景标题\n\n### 全规则标题\n\n正文段落内容。\n\n> 引用文字\n";

    private readonly CultureInfo _originalCulture;
    private IDisposable? _session;

    public TypographyReviewTests()
    {
        _originalCulture = CultureInfo.CurrentCulture;
    }

    public void Dispose()
    {
        _session?.Dispose();
        CultureInfo.CurrentCulture = _originalCulture;
    }

    private static MarkdownStyle BuildReviewStyle() => new()
    {
        HeadingRules = new System.Collections.Generic.Dictionary<int, MarkdownStyle.HeadingRule>
        {
            [2] = new()
            {
                Foreground = AwAUI.Color.FromRgb(0x0A, 0x7F, 0x66),
            },
            [3] = new()
            {
                Foreground = AwAUI.Color.FromRgb(0x7C, 0x3A, 0xED),
                BorderColor = AwAUI.Color.FromRgb(0x11, 0x22, 0x33),
                BorderThickness = 2,
                BorderBottomPadding = 12,
                BackgroundColor = AwAUI.Color.FromRgb(0xEE, 0xF2, 0xFF),
                BackgroundPaddingX = 10,
                BackgroundPaddingY = 6,
                BackgroundCornerRadius = 0.5f,
            },
        },
        QuoteBackgroundColor = AwAUI.Color.FromRgb(0xF6, 0xF8, 0xFA),
        QuoteCornerRadius = 0.5f,
        ParagraphTextIndent = 24,
    };

    private (UIRoot Root, Markdown Markdown) Mount(string markdown, MarkdownStyle style, CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(900, 640) });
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
                ArcTheme.Attach(host.Root);
            }
        };
        var instance = new Markdown
        {
            Text = markdown,
            FontSize = 15,
            StyleOverride = style,
        };
        _session = lifetime.Attach(new Host(instance), []);
        for (var i = 0; i < 12; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
        }
        Console.WriteLine($"[PROBE] view={instance.View is not null} children={root!.RootElement.Children.Count} pipeline={(root.Pipeline is null ? "null" : root.Pipeline.GetType().Name)}");
        return (root!, instance);
    }

    private sealed class ScrollPane(Markdown markdown) : Component
    {
        protected override Node Build()
        {
            return new Div
            {
                Style = "height:640px;width:900px;overflow-y:auto;",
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

    private static string? StyledAncestor(AwAUI.UI.Element? element, string marker)
    {
        for (var node = element?.Parent; node is not null; node = node.Parent)
        {
            var style = node.GetAttribute("style");
            if (style is not null && style.Contains(marker, StringComparison.Ordinal)) return style;
        }
        return null;
    }

    private static List<string> CollectStyles(AwAUI.UI.Element element, string marker)
    {
        var found = new List<string>();
        var style = element.GetAttribute("style");
        if (style is not null && style.Contains(marker, StringComparison.Ordinal)) found.Add(style);
        foreach (var child in element.Children) found.AddRange(CollectStyles(child, marker));
        return found;
    }

    [Fact]
    public void ToMarkdownStyle_ParamlessCallsShareCache_AndParamCallsStayIsolated()
    {
        var theme = StreamMarkTheme.Light;
        var first = theme.ToMarkdownStyle();
        var second = theme.ToMarkdownStyle();
        Assert.Same(first, second);

        var rules = new System.Collections.Generic.Dictionary<int, MarkdownStyle.HeadingRule>
        {
            [1] = new() { Foreground = AwAUI.Color.FromRgb(0x01, 0x02, 0x03) },
        };
        var custom = theme.ToMarkdownStyle(rules, AwAUI.Color.FromRgb(0x10, 0x20, 0x30), 3.5f, 32);
        Assert.NotSame(first, custom);
        Assert.Same(rules, custom.HeadingRules);
        Assert.Equal(AwAUI.Color.FromRgb(0x10, 0x20, 0x30), custom.QuoteBackgroundColor);
        Assert.Equal(3.5f, custom.QuoteCornerRadius);
        Assert.Equal(32, custom.ParagraphTextIndent);

        var after = theme.ToMarkdownStyle();
        Assert.Same(first, after);
        Assert.Null(after.HeadingRules);
        Assert.Null(after.QuoteBackgroundColor);
        Assert.Null(after.ParagraphTextIndent);
    }

    [Fact]
    public void Heading_ForegroundOnlyRule_KeepsDefaultUnderline()
    {
        var (root, _) = Mount(Document, BuildReviewStyle(), CultureInfo.InvariantCulture);
        var underlined = CollectStyles(root.RootElement, "border-bottom");
        Assert.NotEmpty(underlined);
        Assert.Contains(underlined, style => style.Contains("border-bottom:1px solid", StringComparison.Ordinal));
    }

    [Fact]
    public void Heading_FullRule_EmitsFourSidedPaddingPreservingBottom()
    {
        var (root, _) = Mount(Document, BuildReviewStyle(), CultureInfo.InvariantCulture);
        var styled = CollectStyles(root.RootElement, "padding:6.00px 10.00px 12.00px 10.00px;");
        Assert.NotEmpty(styled);
        Assert.All(styled, style => Assert.Contains("border-bottom:2.00px solid", style, StringComparison.Ordinal));
        Assert.DoesNotContain(styled, style => style.Contains("padding:6.00px 10.00px;", StringComparison.Ordinal));
    }

    [Fact]
    public void Quote_RadiusAndPadding_StayInvariantUnderCommaCulture()
    {
        var (root, _) = Mount(Document, BuildReviewStyle(), CultureInfo.GetCultureInfo("de-DE"));
        var radiusStyles = CollectStyles(root.RootElement, "border-radius");
        Assert.NotEmpty(radiusStyles);
        Assert.Contains(radiusStyles, style => style.Contains("border-radius:0.5px;", StringComparison.Ordinal));
        Assert.DoesNotContain(radiusStyles, style => style.Contains("0,5", StringComparison.Ordinal));
    }
}
