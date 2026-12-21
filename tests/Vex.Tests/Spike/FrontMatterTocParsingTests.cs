using System.Linq;
using System.Threading.Tasks;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using StreamMark.Core.Streaming;
using Vex.ExtraDiagrams;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class FrontMatterTocParsingTests
{
    [Fact]
    public void Parser_ExtractsLeadingFrontMatter()
    {
        var markdown = "---\ntitle: 我的作品\ntags:\n  - 写作\n  - 工具\n---\n\n# 正文标题\n\n段落。\n";
        var blocks = MarkdownParser.Parse(markdown);
        var frontMatter = blocks.OfType<FrontMatterBlock>().SingleOrDefault();
        Assert.NotNull(frontMatter);
        Assert.False(frontMatter!.IsOpen);
        Assert.Contains("title: 我的作品", frontMatter.Yaml);
        var entries = StreamMark.AwAUI.Rendering.FrontMatterBlockView.ParseEntries(frontMatter.Yaml);
        Assert.Equal(2, entries.Count);
        Assert.Equal("title", entries[0].Key);
        Assert.Equal("我的作品", entries[0].Values.Single());
        Assert.Equal(2, entries[1].Values.Count);
        Assert.Equal("写作", entries[1].Values[0]);
        Assert.Equal(blocks.OfType<HeadingBlock>().Single().Level, 1);
    }

    [Fact]
    public async Task Parser_StreamingUnclosedFrontMatter_StaysOpen()
    {
        var document = new StreamingDocument();
        document.Append("---\ntitle: 草稿\n");
        document.Complete();
        await document.WhenIdle();
        var frontMatter = document.Latest.Blocks.OfType<FrontMatterBlock>().SingleOrDefault();
        Assert.NotNull(frontMatter);
        Assert.True(frontMatter!.IsOpen);
        Assert.Contains("title: 草稿", frontMatter.Yaml);
    }

    [Fact]
    public void Parser_BodyHorizontalRules_UnaffectedByFrontMatter()
    {
        var markdown = "---\nkey: value\n---\n\n第一段\n\n---\n\n第二段\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.NotNull(blocks.OfType<FrontMatterBlock>().SingleOrDefault());
        Assert.Single(blocks.OfType<ThematicBreakBlock>());
        Assert.Equal(2, blocks.OfType<ParagraphBlock>().Count());
        Assert.Empty(blocks.OfType<HeadingBlock>());
    }

    [Fact]
    public void Parser_DashesWithoutFrontMatterContext_IsThematicBreak()
    {
        var markdown = "普通段落\n\n---\n\n第二段\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Empty(blocks.OfType<FrontMatterBlock>());
        Assert.Single(blocks.OfType<ThematicBreakBlock>());
    }

    [Fact]
    public void Parser_TocPlaceholder_BecomesTocBlock()
    {
        var markdown = "# 指南\n\n[TOC]\n\n## 安装\n\n内容。\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Single(blocks.OfType<TocBlock>());
        Assert.DoesNotContain(blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Content.Text.Contains("[TOC]"));
        Assert.NotNull(blocks.OfType<HeadingBlock>().FirstOrDefault(heading => heading.Level == 2));
    }

    [Fact]
    public void Parser_TocLiteralInsideSentence_StaysParagraph()
    {
        var markdown = "参考 [TOC] 语法。\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Empty(blocks.OfType<TocBlock>());
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }

    [Fact]
    public void ExtraDiagrams_UseCaseBetaHeadRecognized()
    {
        Assert.True(ExtraDiagramRenderer.TryRender("usecase-beta\nactor U\nU --> Login", new Mermaider.Models.RenderOptions(), out _));
    }
}
