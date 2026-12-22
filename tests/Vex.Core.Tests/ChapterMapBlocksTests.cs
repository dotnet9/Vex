using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class ChapterMapBlocksTests
{
    private const string Sample = "# 计划\n\n开篇段落，讲述背景。\n\n## 背景\n\n- 要点一\n- 要点二\n\n```csharp\nvar answer = 42;\n```\n\n> 引用一段提示\n\n| 列一 | 列二 |\n| --- | --- |\n| 甲 | 乙 |\n";

    [Fact]
    public void Parse_ListsAllBlockKinds()
    {
        var blocks = ChapterMapBlocks.Parse(Sample);
        var kinds = blocks.Select(item => item.Kind).ToList();
        Assert.Contains("heading", kinds);
        Assert.Contains("paragraph", kinds);
        Assert.Contains("list", kinds);
        Assert.Contains("code", kinds);
        Assert.Contains("quote", kinds);
        Assert.Contains("table", kinds);
    }

    [Fact]
    public void Parse_CleansMarkdownMarkersFromPlain()
    {
        var blocks = ChapterMapBlocks.Parse("# **加粗** 和 [链接](https://example.com) 与 `代码`\n");
        var heading = blocks.Single();
        Assert.Equal("加粗 和 链接 与 代码", heading.Plain);
    }

    [Fact]
    public void Parse_MergesListRunsIntoSingleBlock()
    {
        var blocks = ChapterMapBlocks.Parse("- 普通项\n    - 子项\n- [x] 已完成\n- [ ] 未完成\n");
        var lists = blocks.Where(item => item.Kind == "list").ToList();
        Assert.Single(lists);
        Assert.Null(lists[0].Checked);
        Assert.Contains("子项", lists[0].Raw);
        Assert.Contains("- [x] 已完成", lists[0].Raw);
        Assert.DoesNotContain("- 普通项", lists[0].Plain);
        Assert.StartsWith("普通项", lists[0].Plain);
    }

    [Fact]
    public void Parse_KeepsHtmlComponentWhole()
    {
        var blocks = ChapterMapBlocks.Parse("<details>\n\n## 内部标题\n\n- 内部列表\n\n</details>\n\n后续段落\n");
        var component = blocks.Single(item => item.Raw.Contains("<details>"));
        Assert.Contains("内部标题", component.Raw);
        Assert.Contains("</details>", component.Raw);
        Assert.Equal("paragraph", component.Kind);
        Assert.Equal("后续段落", blocks[^1].Plain);
    }

    [Fact]
    public void Parse_RecognizesTocLine()
    {
        var blocks = ChapterMapBlocks.Parse("# 标题\n\n[TOC]\n\n正文\n");
        Assert.Equal("toc", blocks.Single(item => item.Kind == "toc").Kind);
    }

    [Fact]
    public void Parse_LabelsCodeLanguageAndTableRows()
    {
        var blocks = ChapterMapBlocks.Parse(Sample);
        var code = blocks.Single(item => item.Kind == "code");
        Assert.Equal("csharp", code.Language);
        var table = blocks.Single(item => item.Kind == "table");
        Assert.Contains("1", table.Label);
    }

    [Fact]
    public void Parse_SkipsFrontMatterAsBlock()
    {
        var blocks = ChapterMapBlocks.Parse("---\ntitle: 笔记\n---\n\n# 正文\n");
        Assert.Equal("frontmatter", blocks[0].Kind);
        Assert.Equal("heading", blocks[1].Kind);
    }

    [Fact]
    public void Clip_TruncatesByGraphemeWithEllipsis()
    {
        Assert.Equal("abcdef", ChapterMapBlocks.Clip("abcdef", 6));
        Assert.Equal("abc…", ChapterMapBlocks.Clip("abcdef", 3));
        Assert.Equal(string.Empty, ChapterMapBlocks.Clip("abcdef", 0));
        Assert.Equal(4, ChapterMapBlocks.Clip("abcdef", 3).Length);
    }

    [Fact]
    public void Tree_FromBlocks_NestsContentUnderHeadings()
    {
        var document = new MarkdownChapterDocument(Sample);
        var tree = ChapterMapTree.FromBlocks(document, "未命名文档", 30, showParagraphs: true, showLists: true, showBlocks: true);
        var root = tree.Root;
        Assert.Equal("计划", root.Title);
        var background = root.Children.Single(item => item.IsHeading);
        Assert.Equal("背景", background.Title);
        var kinds = background.Children.Select(item => item.Kind).ToList();
        Assert.Contains("list", kinds);
        Assert.Contains("code", kinds);
        Assert.Contains("quote", kinds);
        Assert.Contains("table", kinds);
        var paragraphNode = root.Children.Single(item => item.Kind == "paragraph");
        Assert.Equal("开篇段落，讲述背景。", paragraphNode.Title);
    }

    [Fact]
    public void Tree_FromBlocks_KeepsHeadingOffsetsMatchingChapters()
    {
        var document = new MarkdownChapterDocument(Sample);
        var tree = ChapterMapTree.FromBlocks(document, "未命名文档", 30, true, true, true);
        var headingNode = tree.Root.Children.Single(item => item.IsHeading);
        var chapter = document.Chapters.Single(item => item.Title == "背景");
        Assert.Equal(chapter.Start, headingNode.Start);
    }

    [Fact]
    public void Tree_FromBlocks_RespectsVisibilityFlags()
    {
        var document = new MarkdownChapterDocument(Sample);
        var tree = ChapterMapTree.FromBlocks(document, "未命名文档", 30, showParagraphs: false, showLists: false, showBlocks: false);
        Assert.Single(tree.Root.Children);
        Assert.True(tree.Root.Children[0].IsHeading);

        var withSummaries = ChapterMapTree.FromBlocks(document, "未命名文档", 2, true, true, true);
        var background = withSummaries.Root.Children.First(item => item.IsHeading);
        var listNode = background.Children.First(item => item.Kind == "list");
        Assert.Equal("要点…", listNode.Title);
    }

    [Fact]
    public void Prune_HidesSubtreesOfCollapsedNodes()
    {
        var document = new MarkdownChapterDocument(Sample);
        var tree = ChapterMapTree.FromBlocks(document, "未命名文档", 30, true, true, true);
        var background = tree.Root.Children.Single(item => item.IsHeading);
        var pruned = tree.Prune(new HashSet<int> { background.Start });
        var prunedBackground = pruned.Root.Children.Single(item => item.IsHeading);
        Assert.Empty(prunedBackground.Children);
        Assert.Equal(tree.Nodes.Count - background.Children.Count, pruned.Nodes.Count);
    }
}
