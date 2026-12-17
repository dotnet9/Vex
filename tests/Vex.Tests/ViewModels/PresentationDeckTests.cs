using Vex.Modules.Workspace.ViewModels;
using Xunit;

namespace Vex.Tests.ViewModels;

public sealed class PresentationDeckTests
{
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void SlidesKeepOriginalLineNumbersAndOffsets(string newline)
    {
        var source = string.Join(newline, "---", "title: meta", "---", "# 主标题", "正文", "", "## 第二节", "", "### 小节", "内容");
        var pages = PresentationDeck.Create(source, "文档");
        Assert.Equal([4, 7, 9], pages.Select(s => s.Heading.Line));
        Assert.Equal([1, 2, 3], pages.Select(s => s.Heading.Level));
        Assert.Equal(["主标题", "第二节", "小节"], pages.Select(s => s.Title));
        Assert.Equal(["正文", "", "内容"], pages.Select(s => s.Content));
        Assert.Equal(source.IndexOf("###", StringComparison.Ordinal), pages[2].Heading.SourceOffset);
    }

    [Fact]
    public void RulesSeparateUntitledSlidesWithoutSplittingFencedExamples()
    {
        const string code = "```md\n# 示例\n---\n```";
        var slides = PresentationDeck.Create("开场\n\n---\n\n" + code + "\n\n***\n\n___\n\n结束", "演示");
        Assert.Equal(["开场", code, "结束"], slides.Select(s => s.Content));
        Assert.All(slides, s => Assert.Equal("演示", s.Heading.Title));
    }

    [Fact]
    public void EmptyDocumentHasOneAddressableSlide()
    {
        var page = Assert.Single(PresentationDeck.Create("", "未命名"));
        Assert.Equal(0, page.Index);
        Assert.Equal("未命名", page.Heading.Title);
        Assert.Empty(page.Content);
    }
}
