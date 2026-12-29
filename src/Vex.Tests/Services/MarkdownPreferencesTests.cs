using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Core.Models;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class MarkdownPreferencesTests
{
    [Fact]
    public void MarkdownSyntaxCanChangeIndependentlyFromSourceHighlighting()
    {
        var options = new WritingPreferences
        {
            SyntaxHighlight = true,
            Markdown = new(false, false, false, false, false, false, false),
            IndentSize = 3,
            AutoPair = false
        };
        var saved = options.Apply(new AppSettings());
        var loaded = WritingPreferences.From(saved);
        Assert.Equal(options.Markdown, loaded.Markdown);
        Assert.True(loaded.SyntaxHighlight);
        Assert.Equal(3, loaded.IndentSize);
        Assert.False(loaded.AutoPair);
        using var pipeline = new DocumentMarkdownPipeline();
        Assert.NotNull(pipeline.Services.FindDiagramRenderer("mermaid"));
        pipeline.Configure(loaded.Markdown);
        var profile = pipeline.Services.Profile;
        Assert.False(profile.EnableAutoLinks);
        Assert.False(profile.EnableMathematics);
        Assert.False(profile.SoftlineBreakAsHardline);
        Assert.Null(pipeline.Services.FindDiagramRenderer("mermaid"));
    }

    [Fact]
    public void InlineRulesRenderMarksScriptsAndChemicalIndices()
    {
        using var pipeline = new DocumentMarkdownPipeline();
        const string sample = @"==标记== H~2~O x^2^ $\ce{H2O}$ ~~删除~~";
        var text = MarkdownParser.Parse(sample, pipeline.Services.Profile).OfType<ParagraphBlock>().Single().Content;
        Assert.Equal("标记 H2O x2 H2O 删除", text.Text);
        Assert.Contains(text.Spans, span => span.Style.HasFlag(InlineStyle.Mark));
        Assert.Contains(text.Spans, span => span.Style.HasFlag(InlineStyle.Superscript));
        Assert.Contains(text.Spans, span => span.Style.HasFlag(InlineStyle.Strikethrough));
        Assert.Equal(2, text.Spans.Count(span => span.Style.HasFlag(InlineStyle.Subscript)));
        pipeline.Configure(new MarkdownPreferences(Chemistry: false, Highlight: false, Subscript: false));
        var literal = MarkdownParser.Parse(sample, pipeline.Services.Profile).OfType<ParagraphBlock>().Single().Content;
        Assert.Equal(@"==标记== H~2~O x^2^ $\ce{H2O}$ 删除", literal.Text);
    }

    [Theory]
    [InlineData("a", "a(", 2, "a()")]
    [InlineData("[]", "[]]", 2, "[]")]
    [InlineData("中", "中【", 2, "中【】")]
    [InlineData("don", "don'", 4, null)]
    [InlineData("ab", "a[b", 2, null)]
    [InlineData("", "abc", 3, null)]
    [InlineData("\\", "\\[", 2, null)]
    public void PairOnlySingleUnescapedCharacters(string previous, string edited, int caret, string? expected)
    {
        Assert.Equal(expected, MarkdownTyping.Pair(previous, edited, caret)?.Text);
    }
}
