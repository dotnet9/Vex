using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class ImageStripParsingTests
{
    [Fact]
    public void ParagraphWithTwoImagesOnly_BecomesStrip()
    {
        var markdown = "<img src=\"a.png\"/> <img src=\"b.png\"/>\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Single(blocks.OfType<ImageStripBlock>());
        Assert.Empty(blocks.OfType<ParagraphBlock>());
        var strip = blocks.OfType<ImageStripBlock>().Single();
        Assert.Equal(["a.png", "b.png"], strip.Sources.ToArray());
    }

    [Fact]
    public void ParagraphWithImageAndText_StaysParagraph()
    {
        var markdown = "<img src=\"a.png\"/> 图片说明文字\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Empty(blocks.OfType<ImageStripBlock>());
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }

    [Fact]
    public void SingleImageParagraph_StaysParagraph()
    {
        var markdown = "<img src=\"a.png\"/>\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Empty(blocks.OfType<ImageStripBlock>());
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }
}
