using System;
using System.Linq;
using AwA.Arc;
using StreamMark.Core.Highlighting;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class CodeHighlightingTests
{
    [Fact]
    public void Enable_MakesEngineAvailable()
    {
        ArcHighlighting.Enable();
        Assert.True(ArcHighlighting.IsEnabled);
        Assert.True(MarkdownCodeHighlighter.Shared.SupportsLanguage("csharp"));
        Assert.True(MarkdownCodeHighlighter.Shared.SupportsLanguage("json"));
        Assert.False(MarkdownCodeHighlighter.Shared.SupportsLanguage("not-a-language"));
    }

    [Fact]
    public void CsharpSession_ProducesColoredTokens()
    {
        ArcHighlighting.Enable();
        using var session = MarkdownCodeHighlighter.Shared.CreateSession("csharp", HighlightThemeKind.Light);
        var lines = session.Update("public sealed record DocumentInfo(string Path);\nvar x = 1;");
        Assert.Equal(2, lines.Count);
        var colored = lines.SelectMany(line => line)
            .Count(token => (token.Foreground & 0xFFFFFF) != 0);
        Assert.True(colored >= 4, "colored=" + colored);
    }

    [Fact]
    public void StringKeywordAndComment_GetDistinctColors()
    {
        ArcHighlighting.Enable();
        using var session = MarkdownCodeHighlighter.Shared.CreateSession("csharp", HighlightThemeKind.Light);
        var tokens = session.Update("// note\nvar message = \"hello\";").SelectMany(line => line).ToList();
        Assert.NotEmpty(tokens);
        Assert.All(tokens, token => Assert.True(token.Start >= 0 && token.Length > 0));
        Assert.Equal(tokens.Count, tokens.DistinctBy(token => (token.Start, token.Length)).Count());
        Assert.True(tokens.GroupBy(token => token.Foreground).Count() >= 3, "distinct-fg=" + tokens.GroupBy(token => token.Foreground).Count());
    }

    [Fact]
    public void ThemeColors_DifferBetweenDarkAndLight()
    {
        ArcHighlighting.Enable();
        var dark = MarkdownCodeHighlighter.Shared.GetThemeColors(HighlightThemeKind.Dark);
        var light = MarkdownCodeHighlighter.Shared.GetThemeColors(HighlightThemeKind.Light);
        Assert.NotEqual(dark, light);
    }
}
