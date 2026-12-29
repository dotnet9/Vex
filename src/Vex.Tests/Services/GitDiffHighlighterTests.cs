using System.Text.RegularExpressions;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class GitDiffHighlighterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TokenCssDeclaresValidHexColors(bool isDark)
    {
        var css = new GitDiffHighlighter().BuildTokenCss(isDark);

        Assert.NotEmpty(css);
        Assert.Equal(css.Split("{ color: ").Length - 1, Regex.Matches(css, @"\{ color: #[0-9a-f]{6}; \}").Count);
    }

    [Fact]
    public void MarkdownDiffSplitsIntoTokenPieces()
    {
        var highlighter = new GitDiffHighlighter();
        highlighter.SetSource("笔记/架构设计.md");

        var pieces = highlighter.TokenizeLines(["## 架构总览"])[0];

        Assert.Equal("## 架构总览", string.Concat(pieces.Select(piece => piece.Text)));
        Assert.Contains(pieces, piece => piece.CssClass.StartsWith("tk-", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownExtensionFallsBackToPlainPiece()
    {
        var highlighter = new GitDiffHighlighter();
        highlighter.SetSource("notes.unknown-ext");

        var piece = Assert.Single(highlighter.TokenizeLines(["plain text"])[0]);

        Assert.Equal(new DiffTokenPiece("tk", "plain text"), piece);
    }
}
