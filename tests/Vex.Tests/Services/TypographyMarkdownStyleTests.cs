using AwAUI.Text;
using StreamMark.AwAUI.Rendering;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class TypographyMarkdownStyleTests
{
    private static TypographyService CreateService()
    {
        return new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json"));
    }

    [Fact]
    public void InkBlack_HeadingScaleSerifAndParagraphIndent()
    {
        var service = CreateService();
        var style = service.BuildMarkdownStyle("InkBlack", dark: false, size: 17, leading: 2.0);

        var h1 = Assert.IsType<MarkdownStyle.HeadingRule>(style.HeadingRules![1]);
        Assert.Equal(2.15, h1.FontSizeScale!.Value, 4);
        Assert.Equal(600, h1.FontWeight!.Value);
        var h2 = Assert.IsType<MarkdownStyle.HeadingRule>(style.HeadingRules![2]);
        Assert.Equal(1.45, h2.FontSizeScale!.Value, 4);
        Assert.Equal(600, h2.FontWeight!.Value);
        Assert.Equal(1.6 * (1.45 * 17.0), h2.TopMargin!.Value, 4);

        Assert.Equal(2.0 * 17.0, style.ParagraphTextIndent!.Value, 4);
        Assert.Contains("Noto Serif CJK SC", style.FontFamilies[0]);
    }

    [Fact]
    public void SoftSage_HeadingCenteringBorderAndQuoteBackground()
    {
        var service = CreateService();
        var style = service.BuildMarkdownStyle("SoftSage", dark: false, size: 15, leading: 1.85);

        var h1 = Assert.IsType<MarkdownStyle.HeadingRule>(style.HeadingRules![1]);
        Assert.Equal(TextAlign.Center, h1.Alignment);
        Assert.Equal(700, h1.FontWeight!.Value);
        Assert.Equal(1.9, h1.FontSizeScale!.Value);
        Assert.True(h1.BorderColor.HasValue);

        var h2 = Assert.IsType<MarkdownStyle.HeadingRule>(style.HeadingRules![2]);
        Assert.Equal(TextAlign.Center, h2.Alignment);
        Assert.NotNull(h2.BackgroundColor);
        Assert.Equal(0.5 * 1.35 * 15, h2.BackgroundPaddingY!.Value, 2);

        Assert.True(style.QuoteBackgroundColor.HasValue);
    }

    [Fact]
    public void LanQingHeadingColor_AppliesAccentAndInkBlackFallsBackToForeground()
    {
        var service = CreateService();
        var lanqing = service.BuildMarkdownStyle("LanQing", dark: false, size: 16, leading: 1.75);
        var lanqingAccent = service.Find("LanQing")!.LightColor;
        var h2 = Assert.IsType<MarkdownStyle.HeadingRule>(lanqing.HeadingRules![2]);
        Assert.True(h2.Foreground.HasValue);
        Assert.True(AwAUI.Color.TryParse(service.Find("LanQing")!.LightColor, out var accent));
        Assert.Equal(accent.R, h2.Foreground!.Value.R);
        Assert.Equal(accent.G, h2.Foreground!.Value.G);
        Assert.Equal(accent.B, h2.Foreground!.Value.B);
        var inkBlack = service.BuildMarkdownStyle("InkBlack", dark: false, size: 17, leading: 2.0);
        var h3 = Assert.IsType<MarkdownStyle.HeadingRule>(inkBlack.HeadingRules![3]);
        Assert.True(h3.Foreground.HasValue);
        Assert.Equal(inkBlack.ForegroundColor, h3.Foreground!.Value);
    }

    [Fact]
    public void MetricsFlowIntoStyle()
    {
        var service = CreateService();
        var style = service.BuildMarkdownStyle("Simple", dark: false, size: 16, leading: 1.9);

        Assert.Equal(16, style.FontSize);
        Assert.Equal(16 * 1.9, style.LineHeight, 4);
        Assert.Equal(650, Assert.IsType<MarkdownStyle.HeadingRule>(style.HeadingRules![1]).FontWeight);
    }
}
