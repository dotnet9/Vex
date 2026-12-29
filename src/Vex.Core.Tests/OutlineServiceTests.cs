using Vex.Core.Outline;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class OutlineServiceTests
{
    [Fact]
    public void Extract_ListsHeadingsWithLevelsAndLines()
    {
        var markdown = "# 标题一\n\n正文。\n\n## 标题二\n\n### 标题三\n";
        var items = OutlineService.Extract(markdown);
        Assert.Equal(3, items.Count);
        Assert.Equal(1, items[0].Level);
        Assert.Equal("标题一", items[0].Title);
        Assert.Equal(1, items[0].Line);
        Assert.Equal(2, items[1].Level);
        Assert.Equal("标题二", items[1].Title);
        Assert.Equal(5, items[1].Line);
        Assert.Equal(3, items[2].Level);
    }

    [Fact]
    public void Extract_IgnoresHeadingsInsideCodeFences()
    {
        var markdown = "# 真标题\n\n```markdown\n# 伪标题\n```\n";
        var items = OutlineService.Extract(markdown);
        Assert.Single(items);
        Assert.Equal("真标题", items[0].Title);
    }

    [Fact]
    public void Extract_IgnoresHeadingsInsideYamlFrontMatter()
    {
        var markdown = "---\ntitle: not-a-heading\n---\n\n# 正文标题\n";
        var items = OutlineService.Extract(markdown);
        Assert.Single(items);
        Assert.Equal("正文标题", items[0].Title);
    }

    [Fact]
    public void Extract_PlainTitleFromInlineFormatting()
    {
        var markdown = "# **加粗** 和 `代码` 与 [链接](https://example.com)\n";
        var items = OutlineService.Extract(markdown);
        Assert.Single(items);
        Assert.Contains("加粗", items[0].Title);
        Assert.Contains("代码", items[0].Title);
        Assert.DoesNotContain("**", items[0].Title);
        Assert.DoesNotContain("[", items[0].Title);
    }

    [Fact]
    public void Extract_SkipsEmptyHeadings()
    {
        var items = OutlineService.Extract("#\n\n##\n\n# 实标题\n");
        Assert.Single(items);
    }

    [Fact]
    public void Extract_EmptyMarkdownReturnsEmpty()
    {
        Assert.Empty(OutlineService.Extract(""));
    }

    [Fact]
    public void WithNumbers_AssignsHierarchicalNumbers()
    {
        var markdown = "# 甲\n\n## 甲乙\n\n## 甲丙\n\n# 乙\n\n## 乙甲\n";
        var items = OutlineService.WithNumbers(OutlineService.Extract(markdown));
        Assert.Equal("1", items[0].Number);
        Assert.Equal("1.1", items[1].Number);
        Assert.Equal("1.2", items[2].Number);
        Assert.Equal("2", items[3].Number);
        Assert.Equal("2.1", items[4].Number);
    }

    [Fact]
    public void Extract_HandlesCrlfLineNumbers()
    {
        var markdown = "# 第一\r\n\r\n## 第二\r\n";
        var items = OutlineService.Extract(markdown);
        Assert.Equal(2, items.Count);
        Assert.Equal(1, items[0].Line);
        Assert.Equal(3, items[1].Line);
    }
}
