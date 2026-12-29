using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class InlineMarkdownTests
{
    [Fact]
    public void Inline_BoldSpanDetected()
    {
        var blocks = MarkdownParser.Parse("**加粗正文**");
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Contains(paragraph.Content.Spans, span => span.Style.HasFlag(InlineStyle.Bold));
        Assert.Equal("加粗正文", paragraph.Content.Text);
    }

    [Fact]
    public void Inline_CodeSpanDetected()
    {
        var blocks = MarkdownParser.Parse("前缀 `代码片段` 后缀");
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Contains(paragraph.Content.Spans, span => span.Style.HasFlag(InlineStyle.Code));
    }

    [Fact]
    public void Inline_LinkTargetExtracted()
    {
        var blocks = MarkdownParser.Parse("访问 [官网](https://example.com) 了解。");
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Contains(paragraph.Content.Spans, span => span.Style.HasFlag(InlineStyle.Link));
        Assert.NotEmpty(paragraph.Content.Links);
        Assert.Equal("https://example.com", paragraph.Content.Links[0].Url);
    }

    [Fact]
    public void Inline_PlainTextHasNoSpans()
    {
        var blocks = MarkdownParser.Parse("纯文本正文。");
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Equal("纯文本正文。", paragraph.Content.Text);
    }

    [Fact]
    public void Block_NestedQuoteWithList()
    {
        var markdown = "> 引用开始\n> - 列表项\n";
        var blocks = MarkdownParser.Parse(markdown);
        var quote = blocks.OfType<QuoteBlock>().SingleOrDefault();
        Assert.NotNull(quote);
        Assert.Contains(quote!.Children, c => c is ListBlock);
    }

    [Fact]
    public void Block_TableWithAlignment()
    {
        var markdown = "| 左 | 中 |\n| :--- | :---: |\n| 甲 | 乙 |\n";
        var blocks = MarkdownParser.Parse(markdown);
        var table = blocks.OfType<TableBlock>().SingleOrDefault();
        Assert.NotNull(table);
        Assert.Equal(2, table!.Columns.Length);
    }
}
