using Vex.Export;
using Xunit;

namespace Lang.WorkbenchView.ExportTests;

public sealed class MarkdownSlideSlicerTests
{
    [Fact]
    public void Create_SplitsAtHeadingsAndRules()
    {
        var markdown = "# 第一步\n\n内容甲。\n\n---\n\n## 第二步\n\n内容乙。\n";
        var slides = MarkdownSlideSlicer.Create(markdown, "fallback");
        Assert.Equal(2, slides.Count);
        Assert.Equal("第一步", slides[0].Title);
        Assert.Contains("内容甲", slides[0].Content);
        Assert.Equal("第二步", slides[1].Title);
        Assert.Contains("内容乙", slides[1].Content);
    }

    [Fact]
    public void Create_SkipsFrontMatterAndUsesItAsNothing()
    {
        var markdown = "---\ntitle: 文档标题\n---\n\n# 正文标题\n\n内容。\n";
        var slides = MarkdownSlideSlicer.Create(markdown, "fallback");
        Assert.Single(slides);
        Assert.Equal("正文标题", slides[0].Title);
        Assert.DoesNotContain("title:", slides[0].Content);
    }

    [Fact]
    public void Create_ProseBeforeFirstHeadingBecomesFallbackSlide()
    {
        var markdown = "开头说明。\n\n# 章节一\n\n内容。\n";
        var slides = MarkdownSlideSlicer.Create(markdown, "封面");
        Assert.Equal(2, slides.Count);
        Assert.Equal("封面", slides[0].Title);
        Assert.Contains("开头说明", slides[0].Content);
        Assert.Equal("章节一", slides[1].Title);
    }

    [Fact]
    public void Create_IgnoresRulesInsideCodeFence()
    {
        var markdown = "# 标题\n\n```text\n---\n分隔线在代码里\n---\n```\n\n正文。\n";
        var slides = MarkdownSlideSlicer.Create(markdown, "fallback");
        Assert.Single(slides);
        Assert.Contains("---", slides[0].Content);
    }

    [Fact]
    public void Create_EmptyDocumentFallsBackToSingleSlide()
    {
        var slides = MarkdownSlideSlicer.Create("", "空文档");
        Assert.Single(slides);
        Assert.Equal("空文档", slides[0].Title);
    }

    [Fact]
    public void Create_TreatsSetextUnderlineAsHeading()
    {
        var markdown = "前言内容。\n\n引言标题\n---\n\n章节内容。\n";
        var slides = MarkdownSlideSlicer.Create(markdown, "fallback");
        Assert.True(slides.Count >= 2);
        Assert.Equal("引言标题", slides[1].Title);
    }

    [Fact]
    public void StripFrontMatter_RemovesBlockAndKeepsBody()
    {
        Assert.Equal("正文", MarkdownSlideSlicer.StripFrontMatter("---\na: 1\n---\n正文"));
        var blanked = MarkdownSlideSlicer.StripFrontMatter("---\na: 1\n---\n\n正文");
        Assert.DoesNotContain("a:", blanked);
        Assert.Contains("正文", blanked);
        Assert.StartsWith("# 保留", MarkdownSlideSlicer.StripFrontMatter("# 保留\n\n---\n分隔"));
    }
}
