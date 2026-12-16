using Vex.Core.FrontMatter;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class FrontMatterServiceTests
{
    [Fact]
    public void Parse_ExtractsKeyValueEntriesAndBody()
    {
        var result = FrontMatterService.Parse("---\ntitle: 我的第一篇\ntags: 随笔, 生活\n---\n\n# 正文标题\n\n内容。\n");
        Assert.True(result.HasFrontMatter);
        Assert.Equal(2, result.Entries.Count);
        Assert.Equal("title", result.Entries[0].Key);
        Assert.Equal("我的第一篇", result.Entries[0].Value);
        Assert.Equal("tags", result.Entries[1].Key);
        Assert.Contains("# 正文标题", result.Body);
        Assert.DoesNotContain("title:", result.Body);
    }

    [Fact]
    public void Parse_BodyExcludesClosingMarker()
    {
        var result = FrontMatterService.Parse("---\na: 1\n---\n正文");
        Assert.Equal("正文", result.Body);
    }

    [Fact]
    public void Parse_NoFrontMatterWhenFirstLineIsNotMarker()
    {
        var result = FrontMatterService.Parse("# 标题\n\n---\n分隔线\n");
        Assert.False(result.HasFrontMatter);
        Assert.Empty(result.Entries);
        Assert.Contains("# 标题", result.Body);
    }

    [Fact]
    public void Parse_UnclosedMarkerFallsBackToRaw()
    {
        var result = FrontMatterService.Parse("---\ntitle: 没有闭合\n");
        Assert.False(result.HasFrontMatter);
        Assert.Contains("title:", result.Body);
    }

    [Fact]
    public void Parse_HandlesCrlf()
    {
        var result = FrontMatterService.Parse("---\r\ntitle: CRLF\r\n---\r\n\r\n正文\r\n");
        Assert.True(result.HasFrontMatter);
        Assert.Single(result.Entries);
        Assert.Equal("CRLF", result.Entries[0].Value);
        Assert.Contains("正文", result.Body);
    }

    [Fact]
    public void Parse_SkipsBlankLinesInsideBlock()
    {
        var result = FrontMatterService.Parse("---\ntitle: 甲\n\ndate: 2026-01-01\n---\n正文");
        Assert.Equal(2, result.Entries.Count);
    }

    [Fact]
    public void Parse_EmptyMarkdown()
    {
        var result = FrontMatterService.Parse("");
        Assert.False(result.HasFrontMatter);
        Assert.Equal("", result.Body);
    }
}
