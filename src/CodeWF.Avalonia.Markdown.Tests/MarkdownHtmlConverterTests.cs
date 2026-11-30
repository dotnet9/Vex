using CodeWF.Avalonia.Markdown;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>HTML→Markdown 带损失清单转换的契约：丢弃元素/未识别标签入清单且不打断转换。</summary>
public sealed class MarkdownHtmlConverterTests
{
    [Fact]
    public void TableHtmlConvertsWithoutIssues()
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(
            "<table><tr><th>Name</th></tr><tr><td>Vex</td></tr></table>",
            out var issues);

        Assert.Contains("|", markdown);
        Assert.Contains("Name", markdown);
        Assert.Contains("Vex", markdown);
        Assert.Empty(issues);
    }

    [Fact]
    public void IgnoredElementsAreRecordedAsDropped()
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(
            "<div>text<svg><circle r=\"4\"/></svg></div>",
            out var issues);

        Assert.Contains("text", markdown);
        var dropped = Assert.Single(issues);
        Assert.Equal("dropped-element", dropped.Code);
        Assert.Equal("svg", dropped.Detail);
    }

    [Fact]
    public void UnknownElementsAreRecordedAndDegradedToInnerContent()
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(
            "<div>hello<mytag>world</mytag></div>",
            out var issues);

        Assert.Contains("hello", markdown);
        Assert.Contains("world", markdown);
        var unknown = Assert.Single(issues);
        Assert.Equal("unknown-element", unknown.Code);
        Assert.Equal("mytag", unknown.Detail);
    }

    [Fact]
    public void ImageWithoutSrcIsRecordedAsDropped()
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(
            "<div><img alt=\"cover\"><p>after</p></div>",
            out var issues);

        // 缺 src 的图片不产出 markdown（现状语义不变），但损失清单记为图片类。
        Assert.DoesNotContain("![", markdown);
        var dropped = Assert.Single(issues);
        Assert.Equal("dropped-image", dropped.Code);
        Assert.Equal("cover", dropped.Detail);
    }

    [Fact]
    public void LegacyOverloadKeepsWorkingWithoutIssuesChannel()
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(
            "<div>plain<strong>bold</strong></div>");

        Assert.Contains("plain", markdown);
        Assert.Contains("**bold**", markdown);
    }
}
