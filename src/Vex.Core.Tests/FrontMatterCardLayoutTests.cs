using Vex.Core.FrontMatter;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class FrontMatterCardLayoutTests
{
    [Fact]
    public void Create_SplitsCoverTitleChipsAndOthers()
    {
        var entries = new[]
        {
            new FrontMatterEntry("title", "我的第一篇"),
            new FrontMatterEntry("cover", "https://example.com/cover.jpg"),
            new FrontMatterEntry("categories", "[随笔, 生活]"),
            new FrontMatterEntry("tags", "markdown, 工具"),
            new FrontMatterEntry("date", "2026-12-31"),
            new FrontMatterEntry("slug", "hello-world")
        };
        var layout = FrontMatterCardLayout.Create(entries);
        Assert.Equal("https://example.com/cover.jpg", layout.Cover);
        Assert.Equal("我的第一篇", layout.Title);
        Assert.Equal(5, layout.Chips.Count);
        Assert.Equal("category", layout.Chips[0].Kind);
        Assert.Equal("随笔", layout.Chips[0].Label);
        Assert.Equal("生活", layout.Chips[1].Label);
        Assert.Equal("tag", layout.Chips[2].Kind);
        Assert.Equal("date", layout.Chips[4].Kind);
        Assert.Equal("2026-12-31", layout.Chips[4].Label);
        var other = Assert.Single(layout.Others);
        Assert.Equal("slug", other.Key);
    }

    [Fact]
    public void Create_NonImageCoverFallsToOthers()
    {
        var entries = new[] { new FrontMatterEntry("cover", "hello"), new FrontMatterEntry("note", "x") };
        var layout = FrontMatterCardLayout.Create(entries);
        Assert.Equal(string.Empty, layout.Cover);
        Assert.Equal(2, layout.Others.Count);
    }

    [Fact]
    public void Create_DeduplicatesChipsCaseInsensitive()
    {
        var entries = new[] { new FrontMatterEntry("tags", "Vex, vex ,  工具,工具") };
        var layout = FrontMatterCardLayout.Create(entries);
        Assert.Equal(2, layout.Chips.Count);
        Assert.Equal("Vex", layout.Chips[0].Label);
    }

    [Fact]
    public void Create_MergesCategoryAndTagSplitsOnChineseSeparators()
    {
        var entries = new[]
        {
            new FrontMatterEntry("category", "教程"),
            new FrontMatterEntry("keywords", "a；b、c，d")
        };
        var layout = FrontMatterCardLayout.Create(entries);
        Assert.Equal(5, layout.Chips.Count);
        Assert.Equal("b", layout.Chips[2].Label);
        Assert.Equal("d", layout.Chips[4].Label);
    }

    [Fact]
    public void Create_EmptyEntriesYieldsEmptyLayout()
    {
        var layout = FrontMatterCardLayout.Create([]);
        Assert.Equal(string.Empty, layout.Cover);
        Assert.Equal(string.Empty, layout.Title);
        Assert.Empty(layout.Chips);
        Assert.Empty(layout.Others);
    }

    [Theory]
    [InlineData("photo.PNG", true)]
    [InlineData("/assets/pic.svg", true)]
    [InlineData("https://a.b/c.webp?w=100", true)]
    [InlineData("//cdn.a.b/p.avif", true)]
    [InlineData("\"./local.png\"", true)]
    [InlineData("", false)]
    [InlineData("note.txt", false)]
    [InlineData("https://a.b/page", false)]
    public void LooksLikeImage_ClassifiesValues(string value, bool expected)
    {
        Assert.Equal(expected, FrontMatterCardLayout.LooksLikeImage(value));
    }
}
