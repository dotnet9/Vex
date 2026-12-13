using CodeWF.Avalonia.Markdown.Streaming;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public class MarkdownStreamSegmenterTests
{
    private static int BoundaryOf(string text)
    {
        var segmenter = new MarkdownStreamSegmenter();
        segmenter.Scan(text, sourceComplete: false);
        return segmenter.FrozenBoundary;
    }

    private static List<int> ProgressiveBoundaries(string text)
    {
        var segmenter = new MarkdownStreamSegmenter();
        var boundaries = new List<int>(text.Length);
        for (var length = 1; length <= text.Length; length++)
        {
            segmenter.Scan(text[..length], sourceComplete: false);
            boundaries.Add(segmenter.FrozenBoundary);
        }

        return boundaries;
    }

    

    [Fact]
    public void BlankLine_InsideOpenFence_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("```python\nx = 1\n\n"));
    }

    [Fact]
    public void BlankLine_InsideOpenMath_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("$$\nx = 1\n\n"));
    }

    [Fact]
    public void BlankLine_InsideRawHtml_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("<script>\nfoo\n\n"));
    }

    [Fact]
    public void HtmlRaw_CloseLine_FreezesAfter()
    {
        Assert.Equal(23, BoundaryOf("<script>\nfoo\n</script>\nafter"));
    }

    [Fact]
    public void BlankLine_IndentedNextLine_DoesNotFreeze()
    {
        
        Assert.Equal(0, BoundaryOf("para\n\n    code\n"));
    }

    [Fact]
    public void BlankLine_LooseListItem_DoesNotFreeze()
    {
        
        Assert.Equal(0, BoundaryOf("- a\n\n- b\n"));
    }

    [Fact]
    public void BlankLine_QuoteContinuation_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("> a\n\n> b\n"));
    }

    [Fact]
    public void BlankLine_LinkReferenceDefinition_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("para\n\n[a]: /u\n"));
    }

    [Fact]
    public void BlankLine_PlainParagraph_FreezesAtNextLineStart()
    {
        Assert.Equal(6, BoundaryOf("para\n\nnext para\n"));
    }

    [Fact]
    public void BlankLine_SafeIncompletePrefix_FreezesAtLineStart()
    {
        
        Assert.Equal(6, BoundaryOf("para\n\nnext para"));
    }

    

    [Fact]
    public void FenceCloseLine_FreezesAfterClose()
    {
        Assert.Equal(20, BoundaryOf("pre\n\n```cs\ncode\n```\nafter"));
    }

    [Fact]
    public void MathCloseLine_FreezesAfterClose()
    {
        Assert.Equal(8, BoundaryOf("$$\nx\n$$\nafter"));
    }

    [Fact]
    public void SingleLineMath_FreezesAtLineEnd()
    {
        Assert.Equal(8, BoundaryOf("$$ x $$\nafter"));
    }

    [Fact]
    public void AtxHeading_FreezesAtLineEnd_EvenMidDocument()
    {
        Assert.Equal(10, BoundaryOf("para\n# 标题\nrest"));
    }

    [Fact]
    public void ThematicBreak_AfterBlank_FreezesAtLineEnd()
    {
        Assert.Equal(7, BoundaryOf("a\n\n---\nb"));
    }

    

    [Fact]
    public void SetextUnderline_InsideContainer_DoesNotFreeze()
    {
        
        Assert.Equal(0, BoundaryOf("> a\nb\n===\n"));
    }

    [Fact]
    public void DecisiveBlockStart_InsideContainer_DoesNotFreeze()
    {
        Assert.Equal(0, BoundaryOf("> a\n- item\n"));
    }

    [Fact]
    public void Fence_InsideContainer_AtZeroIndent_StillFreezes()
    {
        Assert.Equal(19, BoundaryOf("> a\n```cs\ncode\n```\n"));
    }

    [Fact]
    public void IndentedHeading_InsideContainer_IsContainerContent()
    {
        
        Assert.Equal(0, BoundaryOf("> a\n  # x\n"));
    }

    [Fact]
    public void BlankLine_ClosesContainer_ThenFreezes()
    {
        
        Assert.Equal(5, BoundaryOf("> a\n\nb\n"));
    }

    

    [Fact]
    public void FrontMatter_SuspendsFreeze_UntilCloseLine()
    {
        Assert.Equal(0, BoundaryOf("---\ntitle: x\n"));
        Assert.Equal(17, BoundaryOf("---\ntitle: x\n---\n"));
        Assert.Equal(18, BoundaryOf("---\ntitle: x\n---\n\n正文。\n"));
    }

    [Fact]
    public void LeadingBlank_DisablesFrontMatter_DashLineIsThematic()
    {
        
        Assert.Equal(5, BoundaryOf("\n---\nx\n"));
    }

    

    [Fact]
    public void FenceOpen_InterruptingParagraph_FreezesAtLineStart()
    {
        Assert.Equal(5, BoundaryOf("para\n```cs\n"));
    }

    [Fact]
    public void IncompleteFenceLine_InterruptingParagraph_FreezesAtLineStart()
    {
        
        Assert.Equal(5, BoundaryOf("para\n```cs"));
    }

    [Fact]
    public void QuoteLine_InterruptingParagraph_FreezesAtLineStart()
    {
        Assert.Equal(5, BoundaryOf("para\n> quote\n"));
    }

    [Fact]
    public void ListItem_InterruptingParagraph_FreezesAtLineStart()
    {
        Assert.Equal(5, BoundaryOf("para\n- item\n"));
    }

    [Fact]
    public void OrderedListItem_StartsWithOne_InterruptsParagraph()
    {
        Assert.Equal(5, BoundaryOf("para\n1. x\n"));
    }

    [Fact]
    public void OrderedListItem_StartsWithTwo_IsLazyContinuation()
    {
        
        Assert.Equal(0, BoundaryOf("para\n2. x\n"));
    }

    [Fact]
    public void SetextUnderline_CompletesHeading_FreezesAtLineEnd()
    {
        Assert.Equal(9, BoundaryOf("para\n===\n"));
    }

    

    [Theory]
    [InlineData("para\n\n123")]
    [InlineData("para\n\n123.")]
    [InlineData("para\n\n123. ")]
    public void DigitRunPrefix_WaitsUntilDecided(string text)
    {
        Assert.Equal(0, BoundaryOf(text));
    }

    [Fact]
    public void DigitRunPrefix_TurningIntoParagraph_Freezes()
    {
        Assert.Equal(6, BoundaryOf("para\n\n123x"));
    }

    [Theory]
    [InlineData("para\n-")]
    [InlineData("para\n\n-")]
    [InlineData("para\n=")]
    [InlineData("para\n==")]
    [InlineData("para\n---")]
    [InlineData("para\n#")]
    [InlineData("para\n*")]
    [InlineData("para\n`")]
    [InlineData("para\n~")]
    public void SetextRiskOrIncompleteMarkerPrefix_Waits(string text)
    {
        
        var boundaries = ProgressiveBoundaries(text);
        Assert.All(boundaries, boundary => Assert.Equal(0, boundary));
    }

    [Fact]
    public void DecisivePrefix_FreezesImmediately()
    {
        
        var boundaries = ProgressiveBoundaries("para\n- item");
        Assert.Equal(0, boundaries[4]);  
        Assert.Equal(0, boundaries[5]);  
        Assert.Equal(5, boundaries[6]);  
        Assert.Equal(5, boundaries[^1]);
    }

    [Fact]
    public void IncompleteLine_InsideFence_NoEarlyFreeze()
    {
        
        var boundaries = ProgressiveBoundaries("```cs\ncode - x\n");
        Assert.All(boundaries, boundary => Assert.Equal(0, boundary));
    }

    [Fact]
    public void HtmlBlockType6_RunsUntilBlank()
    {
        Assert.Equal(15, BoundaryOf("<div>\ncontent\n\nafter"));
    }

    

    [Fact]
    public void ProgressiveStreaming_BoundaryIsMonotonic()
    {
        var boundaries = ProgressiveBoundaries("pre\n\n```cs\ncode\n```\nafter text");
        for (var i = 1; i < boundaries.Count; i++)
        {
            Assert.True(boundaries[i] >= boundaries[i - 1], $"边界回退:{boundaries[i - 1]} -> {boundaries[i]}（前缀长度 {i + 1}）");
        }

        Assert.Equal(20, boundaries[^1]);
    }

    

    [Fact]
    public void OpenFenceState_IsExposedWhileInsideFence()
    {
        var segmenter = new MarkdownStreamSegmenter();
        segmenter.Scan("para\n```cs\ncode", sourceComplete: false);
        Assert.True(segmenter.IsScanningFence);
        Assert.Equal(('`', 3), segmenter.OpenFence);
        Assert.Equal(5, segmenter.FrozenBoundary);
    }
}
