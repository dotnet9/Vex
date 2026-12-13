using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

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
        
        Assert.Equal(1, diff.ReplaceStartIndex);
        Assert.Equal(2, diff.ReplaceEndIndex);
        Assert.Contains(tocKey, diff.ExtraKeys);
    }

    [Fact]
    public void FootnoteEditRebuildsGroupInMainRangeInsteadOfFull()
    {
        
        
        
        var oldModel = Parse("first\n\nText [^a]\n\n[^a]: note a\n\n[^b]: note b\n");
        var newModel = Parse("first\n\nText [^a] [^b]\n\n[^a]: note a\n\n[^b]: note b\n");

        var diff = MarkdownDiffService.Compare(oldModel, newModel);

        Assert.False(diff.RequiresFullRender);
        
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

        
        Assert.True(diff.RequiresFullRender);
    }

    [Fact]
    public void AffectedRatioAboveNineTenthsFallsBackToFullRender()
    {
        
        const string template = "Doc [x{0}][ref].\n\n";
        var oldSource = string.Concat(Enumerable.Range(0, 10).Select(i => string.Format(template, i)))
            + "[ref]: https://a.example.com\n";
        var newSource = string.Concat(Enumerable.Range(0, 10).Select(i => string.Format(template, i)))
            + "[ref]: https://b.example.com\n";

        var diff = MarkdownDiffService.Compare(Parse(oldSource), Parse(newSource));

        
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

        
        Assert.Null(diff);
    }

    [Fact]
    public void ParserBuildsReferenceIndexWithLabelsAndSignatures()
    {
        
        
        
        var model = Parse("See [doc][ref] and [^1].\n\n[^1]: note\n\n# Heading\n\n[ref]: https://a.example.com\n");

        Assert.NotNull(model.ReferenceIndex);
        var index = model.ReferenceIndex!;
        Assert.Contains("ref", index.LinkReferenceDefinitions.Keys);
        
        Assert.Contains("^1", index.FootnoteUsers.Keys);
        Assert.Contains("ref", index.LinkRefUsers.Keys);
        Assert.NotEqual(0UL, index.HeadingSignature);
        Assert.NotEqual(0UL, index.FootnoteOrderSignature);

        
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
