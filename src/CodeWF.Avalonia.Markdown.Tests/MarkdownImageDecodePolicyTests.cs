using CodeWF.Avalonia.Markdown.Controls;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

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
        
        Assert.Equal(1024, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860));
        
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
        
        Assert.Equal(800, MarkdownImageDecodePolicy.SelectTargetWidth(800, 860));
        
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
        
        Assert.Equal(1440, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860, 1.5));
        
        Assert.Equal(1024, MarkdownImageDecodePolicy.SelectTargetWidth(4000, 860, 0));
    }

    [Fact]
    public void MissingDisplayWidthFallsBackToTopBucketCappedByNatural()
    {
        
        Assert.Equal(2048, MarkdownImageDecodePolicy.SelectTargetWidth(4000, null));
        Assert.Equal(640, MarkdownImageDecodePolicy.SelectTargetWidth(640, null));
        Assert.Null(MarkdownImageDecodePolicy.SelectTargetWidth(null, null));
    }
}
