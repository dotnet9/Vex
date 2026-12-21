using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ReadingEnhancementTests
{
    [Fact]
    public void FootnoteDefinitions_CarryBackLinkOffsets()
    {
        var markdown = "正文甲[^1]继续。\n\n正文乙[^note]。\n\n[^1]: 第一条脚注\n[^note]: 带标签脚注\n";
        var blocks = MarkdownParser.Parse(markdown);
        var footnotes = blocks.OfType<FootnotesBlock>().SingleOrDefault();
        Assert.NotNull(footnotes);
        Assert.All(footnotes!.Footnotes, footnote => Assert.True(footnote.BackLinks.Length >= 1, footnote.Label));
        var reference = footnotes.Footnotes.Single(footnote => footnote.Order == 1).BackLinks[0];
        Assert.True(markdown.IndexOf("[^1]", System.StringComparison.Ordinal) >= 0);
        Assert.Equal(markdown.IndexOf("[^1]", System.StringComparison.Ordinal), reference);
    }

    [Fact]
    public void RubyAnnotation_ParsesAsInlineObject()
    {
        var markdown = "这是{维刻|wéikè}写作应用。" + Environment.NewLine;
        using var pipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Equal(1, paragraph.Content.Objects.Length);
        Assert.Equal(InlineObjectKind.Ruby, paragraph.Content.Objects[0].Kind);
        var ruby = paragraph.Content.Objects.Single(obj => obj.Kind == InlineObjectKind.Ruby);
        Assert.Equal("维刻", ruby.Value);
        Assert.Equal("wéikè", ruby.Alt);
    }

    [Fact]
    public void MarkdownPreferences_MediaZoom_DefaultsTrueAndRoundsTrip()
    {
        Assert.True(new MarkdownPreferences().MediaZoom);
        var applied = new WritingPreferences().Normalize() with { MediaZoom = false };
        var back = WritingPreferences.From(applied.Apply(new Vex.Core.Models.AppSettings()));
        Assert.False(back.Markdown.MediaZoom);
        Assert.False(back.MediaZoom);
    }
}
