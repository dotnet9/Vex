using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 块级 diff 服务契约：引用反向索引的定向失效（TOC/脚注序/链接引用定义）与
/// 保守回退（能力缺失走旧全局哈希、受影响超九成回全量）。
/// </summary>
public sealed class MarkdownDiffServiceTests
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseAlertBlocks()
        .UseYamlFrontMatter()
        .Build();

    private static MarkdownDocumentModel Parse(string markdown) => MarkdownParser.Parse(markdown, Pipeline);

    [Fact]
    public void HeadingChangeInvalidatesTocBlocksOnly()
    {
        var oldModel = Parse("[TOC]\n\n# Title One\n\nbody\n");
        var newModel = Parse("[TOC]\n\n# Title Two\n\nbody\n");
        var tocKey = oldModel.Blocks[0].SourceSpan.Start;

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        Assert.False(diff.RequiresFullRender);
        // 主区间只覆盖标题块（TOC 在前缀复用，body 在后缀复用）。
        Assert.Equal(1, diff.ReplaceStartIndex);
        Assert.Equal(2, diff.ReplaceEndIndex);
        Assert.Contains(tocKey, diff.ExtraKeys);
    }

    [Fact]
    public void FootnoteEditRebuildsGroupInMainRangeInsteadOfFull()
    {
        // Markdig 的 FootnoteGroup Span 覆盖整篇文档（组块哈希=全文哈希），因此编辑
        // 会把组块拽进主区间、脚注编号随之刷新——关键是旧逻辑在此场景「永远全量」
        // （全局哈希=组哈希必变），新逻辑收敛为主区间替换。
        var oldModel = Parse("first\n\nText [^a]\n\n[^a]: note a\n\n[^b]: note b\n");
        var newModel = Parse("first\n\nText [^a] [^b]\n\n[^a]: note a\n\n[^b]: note b\n");

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        Assert.False(diff.RequiresFullRender);
        // 前缀「first」复用；主区间覆盖编辑段+脚注组（组块哈希=全文哈希必变）。
        Assert.Equal(1, diff.ReplaceStartIndex);
        Assert.Equal(3, diff.ReplaceEndIndex);
    }

    [Fact]
    public void LinkReferenceDefinitionChangeInvalidatesUserBlocks()
    {
        var oldModel = Parse("See [doc][ref].\n\n[ref]: https://a.example.com\n");
        var newModel = Parse("See [doc][ref].\n\n[ref]: https://b.example.com\n");

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        Assert.False(diff.RequiresFullRender);
        // 段落源码未变 → 无主区间替换（NoChange 分支），但 URL 已按新定义重解析 → 散点。
        Assert.Equal(0, diff.OldRemoveCount);
        Assert.Equal(0, diff.NewInsertCount);
        var paragraphKey = oldModel.Blocks[0].SourceSpan.Start;
        Assert.Contains(paragraphKey, diff.ExtraKeys);
    }

    [Fact]
    public void PlainEditWithoutGlobalDependenciesProducesNoExtras()
    {
        var oldModel = Parse("first paragraph\n\nsecond paragraph\n");
        var newModel = Parse("first paragraph\n\nsecond paragraph edited\n");

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        Assert.False(diff.RequiresFullRender);
        Assert.Empty(diff.ExtraKeys);
    }

    [Fact]
    public void MissingReferenceIndexFallsBackToGlobalHashFullRender()
    {
        var oldModel = Parse("Text [^a].\n\n[^a]: note a\n") with { ReferenceIndex = null };
        var newModel = Parse("Text [^a].\n\n[^a]: note a changed\n") with { ReferenceIndex = null };

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        // 能力缺失走旧口径：全局哈希（脚注块哈希变化）不等 → 全量。
        Assert.True(diff.RequiresFullRender);
    }

    [Fact]
    public void AffectedRatioAboveNineTenthsFallsBackToFullRender()
    {
        // 段落之间必须空行（连续行=单一段落）。
        const string template = "Doc [x{0}][ref].\n\n";
        var oldSource = string.Concat(Enumerable.Range(0, 10).Select(i => string.Format(template, i)))
            + "[ref]: https://a.example.com\n";
        var newSource = string.Concat(Enumerable.Range(0, 10).Select(i => string.Format(template, i)))
            + "[ref]: https://b.example.com\n";

        var diff = MarkdownDiffService.Compare(Parse(oldSource), Parse(newSource));

        // 10 个使用块全部受影响（>8 且占比 > 90%）→ 散点不如整篇。
        Assert.True(diff.RequiresFullRender);
    }

    [Fact]
    public void DirtySpanCompareDegradesWhenGlobalDependencyChanged()
    {
        var oldModel = Parse("[TOC]\n\n# Title One\n\nbody\n");
        var newModel = Parse("[TOC]\n\n# Title Two\n\nbody\n");
        var dirtySpan = new MarkdownTextSpan(
            oldModel.Blocks[2].SourceSpan.Start, oldModel.Blocks[2].SourceSpan.End);

        var diff = MarkdownDiffService.TryCompareWithinDirtySpan(oldModel, newModel, dirtySpan);

        // 全局依赖（TOC 签名）变化无法用单一窗口语义表达 → 返回 null 降级 Compare。
        Assert.Null(diff);
    }

    [Fact]
    public void ParserBuildsReferenceIndexWithLabelsAndSignatures()
    {
        // 注意：Markdig 的脚注引用只在定义已出现时回填 Footnote 对象（前向引用拿不到
        // label），所以测例把脚注定义放在引用之前；链接引用定义组由 Markdig 收尾统一
        // 解析，前后皆可。
        var model = Parse("See [doc][ref] and [^1].\n\n[^1]: note\n\n# Heading\n\n[ref]: https://a.example.com\n");

        Assert.NotNull(model.ReferenceIndex);
        var index = model.ReferenceIndex!;
        Assert.Contains("ref", index.LinkReferenceDefinitions.Keys);
        // Markdig 脚注 label 原样保留「^」前缀（[^1] → "^1"）。
        Assert.Contains("^1", index.FootnoteUsers.Keys);
        Assert.Contains("ref", index.LinkRefUsers.Keys);
        Assert.NotEqual(0UL, index.HeadingSignature);
        Assert.NotEqual(0UL, index.FootnoteOrderSignature);

        // 块级标签：段落引用脚注+链接引用；脚注定义块带 DefinedLabels。
        Assert.NotNull(model.Blocks[0].UsedLinkRefLabels);
        Assert.Contains("ref", model.Blocks[0].UsedLinkRefLabels!);
        Assert.NotNull(model.Blocks[0].UsedFootnoteLabels);
        Assert.Contains("^1", model.Blocks[0].UsedFootnoteLabels!);
        var footnoteGroup = model.Blocks.Single(b => b.Kind == MarkdownBlockKind.FootnoteGroup);
        Assert.NotNull(footnoteGroup.DefinedLabels);
        Assert.Contains("^1", footnoteGroup.DefinedLabels!);
    }

    private static MarkdownBlockKind GetKindByKey(MarkdownDocumentModel model, int key)
    {
        return model.Blocks.Single(block => block.SourceSpan.Start == key).Kind;
    }
}
