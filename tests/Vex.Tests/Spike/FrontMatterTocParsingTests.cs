using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Core.FrontMatter;
using Vex.ExtraDiagrams;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class FrontMatterTocParsingTests
{
    [Fact]
    public void Parser_ExtractsLeadingFrontMatter()
    {
        var markdown = "---\ntitle: 我的作品\ntags: 写作, 工具\n---\n\n# 正文标题\n\n段落。\n";
        var frontMatter = FrontMatterService.Parse(markdown);
        Assert.True(frontMatter.HasFrontMatter);
        Assert.Contains("title: 我的作品", frontMatter.RawFrontMatter);
        Assert.Equal(2, frontMatter.Entries.Count);
        Assert.Equal("title", frontMatter.Entries[0].Key);
        Assert.Equal("我的作品", frontMatter.Entries[0].Value);
        var blocks = MarkdownParser.Parse(frontMatter.Body);
        Assert.Equal(1, blocks.OfType<HeadingBlock>().Single().Level);
    }

    [Fact]
    public void Parser_BodyHorizontalRules_UnaffectedByFrontMatter()
    {
        var markdown = "---\nkey: value\n---\n\n第一段\n\n---\n\n第二段\n";
        var frontMatter = FrontMatterService.Parse(markdown);
        Assert.True(frontMatter.HasFrontMatter);
        var blocks = MarkdownParser.Parse(frontMatter.Body);
        Assert.Single(blocks.OfType<ThematicBreakBlock>());
        Assert.Equal(2, blocks.OfType<ParagraphBlock>().Count());
        Assert.Empty(blocks.OfType<HeadingBlock>());
    }

    [Fact]
    public void Parser_DashesWithoutFrontMatterContext_IsThematicBreak()
    {
        var markdown = "普通段落\n\n---\n\n第二段\n";
        Assert.False(FrontMatterService.Parse(markdown).HasFrontMatter);
        var blocks = MarkdownParser.Parse(markdown);
        Assert.Single(blocks.OfType<ThematicBreakBlock>());
    }

    [Fact]
    public void Parser_TocPlaceholder_BecomesTocBlock()
    {
        var markdown = "# 指南\n\n[TOC]\n\n## 安装\n\n内容。\n";
        using var pipeline = new DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        Assert.Single(blocks.OfType<ComponentBlock>(), b => b.Name == TocBlockRule.BlockName);
        Assert.DoesNotContain(blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Content.Text.Contains("[TOC]"));
        Assert.NotNull(blocks.OfType<HeadingBlock>().FirstOrDefault(heading => heading.Level == 2));
    }

    [Fact]
    public void Parser_TocLiteralInsideSentence_StaysParagraph()
    {
        var markdown = "参考 [TOC] 语法。\n";
        using var pipeline = new DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        Assert.DoesNotContain(blocks.OfType<ComponentBlock>(), b => b.Name == TocBlockRule.BlockName);
        Assert.Single(blocks.OfType<ParagraphBlock>());
    }

    [Fact]
    public void ExtraDiagrams_UseCaseBetaHeadRecognized()
    {
        Assert.True(ExtraDiagramRenderer.TryRender("usecase-beta\nactor U\nU --> Login", new Mermaider.Models.RenderOptions(), out _));
    }
}
