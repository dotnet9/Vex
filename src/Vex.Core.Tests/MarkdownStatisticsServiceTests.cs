using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class MarkdownStatisticsServiceTests
{
    private readonly MarkdownStatisticsService _service = new();

    [Fact]
    public void Count_EmptyDocumentReturnsDefaults()
    {
        var stats = _service.Count(string.Empty);
        Assert.Equal(0, stats.Words);
        Assert.Equal(1, stats.Lines);
        Assert.Equal(0, stats.Paragraphs);
        Assert.Equal(0, stats.ReadingMinutes);
    }

    [Fact]
    public void Count_MixedChineseLatinCountsWords()
    {
        var stats = _service.Count("你好 世界 hello world");
        Assert.True(stats.Words >= 4);
    }

    [Fact]
    public void Count_CountsHeadingsAndParagraphs()
    {
        var stats = _service.Count("# 一\n\n段落一。\n\n段落二。\n\n## 二\n\n段落三。");
        Assert.Equal(2, stats.Headings);
        Assert.Equal(3, stats.Paragraphs);
    }

    [Fact]
    public void Count_FencedCodeNotCountedAsProse()
    {
        var stats = _service.Count("```\nyou should not count this sentinel prose\n```\n\n可见正文。");
        Assert.DoesNotContain("sentinel", stats.ToString());
        Assert.True(stats.Words > 0);
    }

    [Fact]
    public void Count_LinesMatchLineBreaks()
    {
        var stats = _service.Count("a\nb\nc");
        Assert.Equal(3, stats.Lines);
    }

    [Fact]
    public void Count_ReadingMinutesFloorAtOne()
    {
        var longText = string.Join(string.Empty, System.Linq.Enumerable.Repeat("词", 800));
        var stats = _service.Count(longText);
        Assert.Equal(2, stats.ReadingMinutes);
    }
}
