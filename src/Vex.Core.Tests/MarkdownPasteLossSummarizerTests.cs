using CodeWF.Avalonia.Markdown;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Core.Tests;

/// <summary>HTML 粘贴损失分类汇总契约：归类、计数与首次出现顺序。</summary>
public sealed class MarkdownPasteLossSummarizerTests
{
    private static MarkdownHtmlConverter.MarkdownHtmlConversionIssue Issue(string code, string detail) => new(code, detail);

    [Fact]
    public void EmptyIssuesSummarizeToEmpty()
    {
        Assert.Empty(MarkdownPasteLossSummarizer.Summarize([]));
    }

    [Fact]
    public void StyleScriptAndMetadataTagsGroupSeparately()
    {
        var summary = MarkdownPasteLossSummarizer.Summarize(
        [
            Issue("dropped-element", "svg"),
            Issue("dropped-element", "style"),
            Issue("dropped-element", "meta"),
            Issue("dropped-element", "svg"),
        ]);

        Assert.Equal(2, summary.Count);
        Assert.Equal(("styles", 3), summary[0]);
        Assert.Equal(("metadata", 1), summary[1]);
    }

    [Fact]
    public void ImageAndUnknownCategoriesAreRecognized()
    {
        var summary = MarkdownPasteLossSummarizer.Summarize(
        [
            Issue("dropped-image", "cover"),
            Issue("unknown-element", "mytag"),
            Issue("dropped-image", "logo"),
        ]);

        Assert.Equal(2, summary.Count);
        Assert.Equal(("image", 2), summary[0]);
        Assert.Equal(("unknown", 1), summary[1]);
    }

    [Fact]
    public void UnrecognizedCombinationsFallIntoOtherCategory()
    {
        var summary = MarkdownPasteLossSummarizer.Summarize(
        [
            Issue("something-new", "?"),
            Issue("dropped-element", "weirdtag"),
        ]);

        var (_, count) = Assert.Single(summary);
        Assert.Equal(2, count);
        Assert.Equal("other", summary[0].Category);
    }

    [Fact]
    public void GroupOrderFollowsFirstAppearance()
    {
        var summary = MarkdownPasteLossSummarizer.Summarize(
        [
            Issue("unknown-element", "a"),
            Issue("dropped-element", "meta"),
            Issue("dropped-image", "b"),
            Issue("unknown-element", "c"),
        ]);

        Assert.Equal(["unknown", "metadata", "image"], summary.Select(pair => pair.Category).ToArray());
    }
}
