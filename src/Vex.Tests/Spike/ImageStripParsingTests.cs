using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class ImageStripParsingTests
{
    [Fact]
    public void ParagraphWithTwoImagesOnly_BecomesStrip()
    {
        var markdown = "<img src=\"a.png\"/> <img src=\"b.png\"/>\n";
        using var pipeline = new DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        var strip = Assert.Single(blocks.OfType<ComponentBlock>(), b => b.Name == ImageStripBlockRule.BlockName);
        Assert.Empty(blocks.OfType<ParagraphBlock>());
        var (sources, _) = ImageStripBlockRule.ReadFrom(strip);
        Assert.Equal(["a.png", "b.png"], sources.ToArray());
    }

    [Fact]
    public void ParagraphWithImageAndText_StaysParagraph()
    {
        var markdown = "<img src=\"a.png\"/> 图片说明文字\n";
        using var pipeline = new DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        Assert.DoesNotContain(blocks.OfType<ComponentBlock>(), b => b.Name == ImageStripBlockRule.BlockName);
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }

    [Fact]
    public void SingleImageParagraph_StaysParagraph()
    {
        var markdown = "<img src=\"a.png\"/>\n";
        using var pipeline = new DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        Assert.DoesNotContain(blocks.OfType<ComponentBlock>(), b => b.Name == ImageStripBlockRule.BlockName);
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }
}
