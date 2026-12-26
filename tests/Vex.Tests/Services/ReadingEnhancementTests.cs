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
    public void FootnoteDefinitions_AdjacentLinesFollowUpstreamParsing()
    {
        var markdown = "正文甲[^1]继续。\n\n正文乙[^note]。\n\n[^1]: 第一条脚注\n[^note]: 带标签脚注\n";
        var blocks = MarkdownParser.Parse(markdown);
        var footnotes = blocks.OfType<FootnotesBlock>().SingleOrDefault();
        Assert.NotNull(footnotes);
        Assert.Equal(2, footnotes!.Footnotes.Length);
        Assert.Contains(footnotes.Footnotes, footnote => footnote.Order == 1);
        Assert.Contains(footnotes.Footnotes, footnote => footnote.Label == "^note");
    }

    [Fact]
    public void FootnoteDefinitions_BlankLineSeparatedCollectAllLabels()
    {
        var markdown = "正文甲[^1]继续。\n\n正文乙[^note]。\n\n[^1]: 第一条脚注\n\n[^note]: 带标签脚注\n";
        var blocks = MarkdownParser.Parse(markdown);
        var footnotes = blocks.OfType<FootnotesBlock>().SingleOrDefault();
        Assert.NotNull(footnotes);
        Assert.Equal(2, footnotes!.Footnotes.Length);
        Assert.Contains(footnotes.Footnotes, footnote => footnote.Label == "^note");
    }

    [Fact]
    public void RubyAnnotation_ParsesAsInlineObject()
    {
        var markdown = "这是{维刻|wéikè}写作应用。" + Environment.NewLine;
        using var pipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        var paragraph = blocks.OfType<ParagraphBlock>().Single();
        Assert.Single(paragraph.Content.Objects);
        Assert.Equal(InlineObjectKind.Component, paragraph.Content.Objects[0].Kind);
        var ruby = paragraph.Content.Objects.Single(obj => obj.Kind == InlineObjectKind.Component && obj.Value == "ruby");
        Assert.Equal("维刻", ruby.Attributes["body"]);
        Assert.Equal("wéikè", ruby.Attributes["ruby"]);
    }

    [Fact]
    public void VexPipeline_CombinedDocumentWithRubyFootnotesTocAndDiagrams_ParsesWithoutCrashing()
    {
        var markdown = """
            ---
            title: 验证文档
            tags: 测试
            ---

            [TOC]

            # 标题甲

            这是{维刻|wéikè}注音测试。

            正文引用[^1]与标签脚注[^note]。

            [^1]: 数字脚注内容
            [^note]: 标签脚注内容

            ```mermaid
            graph TD
            A-->B
            ```

            ```ishikawa
            问题: 根因
            原因甲: 一
            ```

            ## 标题乙

            段落乙内容。
            """;
        using var pipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        Assert.Contains(blocks, b => b is ComponentBlock { Name: "vex-toc" });
        Assert.Contains(blocks, b => b is HeadingBlock);
        Assert.Contains(blocks, b => b is CodeBlock { Language: "mermaid" });
        Assert.Contains(blocks, b => b is CodeBlock { Language: "ishikawa" });
        Assert.Contains(blocks.OfType<ParagraphBlock>(), p =>
            p.Content.Objects.Any(o => o.Kind == InlineObjectKind.Component && o.Value == "ruby"));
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
