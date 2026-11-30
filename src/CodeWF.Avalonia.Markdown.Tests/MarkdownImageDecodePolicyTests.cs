using CodeWF.Avalonia.Markdown.Controls;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>分桶解码策略纯函数口径：只降不升、桶间向上、低于最小桶精确、达桶顶保持原图。</summary>
public sealed class MarkdownImageDecodePolicyTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SelectTargetWidthWithoutNaturalWidthReturnsNull(int naturalWidth)
    {
        Assert.Null(MarkdownImageDecodePolicy.SelectTargetWidth(naturalWidth, 860));
        Assert.Null(MarkdownImageDecodePolicy.SelectTargetWidth(null, 860));
    }

    [Fact]
    public void SelectsNearestBucketAboveDisplayWidth()
    {
        // 显示宽 860 → 桶 1024（不放大原图）。
        Assert.Equal(1024, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860));
        // 显示宽 1900 → 桶 2048。
        Assert.Equal(2048, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 1900));
    }

    [Fact]
    public void DisplayWidthBelowSmallestBucketIsHonoredExactly()
    {
        Assert.Equal(300, MarkdownImageDecodePolicy.SelectTargetWidth(800, 300));
    }

    [Fact]
    public void NeverUpscalesBeyondNaturalWidth()
    {
        // 显示宽落在更高桶，但原图只有 800 → 保持 800。
        Assert.Equal(800, MarkdownImageDecodePolicy.SelectTargetWidth(800, 860));
        // 原图 200、显示需求 500 → 保持 200。
        Assert.Equal(200, MarkdownImageDecodePolicy.SelectTargetWidth(200, 500));
    }

    [Fact]
    public void DisplayWidthAtOrAboveTopBucketKeepsNaturalWidth()
    {
        Assert.Equal(4000, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 2048));
        Assert.Equal(4000, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 2600));
    }

    [Fact]
    public void RenderScalingMultipliesDisplayWidthBeforeBucketing()
    {
        // 860 CSS px × 1.5 缩放 = 1290 → 桶 1440。
        Assert.Equal(1440, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860, 1.5));
        // 非法缩放按 1 处理。
        Assert.Equal(1024, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860, 0));
    }

    [Fact]
    public void MissingDisplayWidthFallsBackToTopBucketCappedByNatural()
    {
        // 无显示宽线索：按桶顶（2048）意图但不超过原图宽。
        Assert.Equal(2048, MarkdownImageDecodePolicy.SelectTargetWidth(4000, null));
        Assert.Equal(640, MarkdownImageDecodePolicy.SelectTargetWidth(640, null));
        Assert.Null(MarkdownImageDecodePolicy.SelectTargetWidth(null, null));
    }
}
