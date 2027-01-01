using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class FindReplaceServiceTests
{
    private const string Sample = "Alpha beta Alpha BETA alpha-beta";

    [Fact]
    public void FindAll_CaseInsensitiveMatchesAll()
    {
        var matches = FindReplaceService.FindAll(Sample, "alpha", new FindOptions());
        Assert.Equal(3, matches.Count);
        Assert.Equal(0, matches[0].Start);
        Assert.Equal(11, matches[1].Start);
        Assert.Equal(22, matches[2].Start);
    }

    [Fact]
    public void FindAll_CaseSensitiveFilters()
    {
        var matches = FindReplaceService.FindAll(Sample, "Alpha", new FindOptions { CaseSensitive = true });
        Assert.Equal(2, matches.Count);
    }

    [Fact]
    public void FindAll_WholeWordFollowsWordBoundarySemantics()
    {
        var matches = FindReplaceService.FindAll(Sample, "alpha", new FindOptions { WholeWord = true });
        Assert.Equal(3, matches.Count);
        var hyphen = FindReplaceService.FindAll("alpha-beta", "alpha", new FindOptions { WholeWord = true });
        Assert.Single(hyphen);
        var under = FindReplaceService.FindAll("alpha_beta", "alpha", new FindOptions { WholeWord = true });
        Assert.Empty(under);
    }

    [Fact]
    public void FindAll_RegexPattern()
    {
        var matches = FindReplaceService.FindAll(Sample, @"BETA|beta", new FindOptions { UseRegex = true });
        Assert.Equal(3, matches.Count);
    }

    [Fact]
    public void FindAll_InvalidRegexReturnsEmpty()
    {
        var matches = FindReplaceService.FindAll(Sample, "([", new FindOptions { UseRegex = true });
        Assert.Empty(matches);
    }

    [Fact]
    public void FindAll_EmptyQueryReturnsEmpty()
    {
        Assert.Empty(FindReplaceService.FindAll(Sample, "", new FindOptions()));
    }

    [Fact]
    public void ReplaceAll_KeepsSurroundingText()
    {
        var result = FindReplaceService.ReplaceAll(Sample, "beta", "GAMMA", new FindOptions());
        Assert.Equal("Alpha GAMMA Alpha GAMMA alpha-GAMMA", result);
    }

    [Fact]
    public void ReplaceAll_WholeWordOnly()
    {
        var result = FindReplaceService.ReplaceAll(Sample, "alpha", "Ω", new FindOptions { WholeWord = true });
        Assert.Equal("Ω beta Ω BETA Ω-beta", result);
    }

    [Fact]
    public void ReplaceAll_RegexGroups()
    {
        var result = FindReplaceService.ReplaceAll("a1 b2", @"(\w)(\d)", "$2$1", new FindOptions { UseRegex = true });
        Assert.Equal("1a 2b", result);
    }

    [Fact]
    public void NextIndex_CyclesForwardAndBackward()
    {
        var matches = FindReplaceService.FindAll(Sample, "Alpha", new FindOptions { CaseSensitive = true });
        var first = FindReplaceService.NextIndex(matches, 0, backwards: false);
        Assert.Equal(0, first);
        var second = FindReplaceService.NextIndex(matches, matches[0].Start + matches[0].Length, backwards: false);
        Assert.Equal(1, second);
        var wrapped = FindReplaceService.NextIndex(matches, 100, backwards: false);
        Assert.Equal(0, wrapped);
        var before = FindReplaceService.NextIndex(matches, 11, backwards: true);
        Assert.Equal(0, before);
    }

    [Fact]
    public void FindAll_ChineseTextMatches()
    {
        var matches = FindReplaceService.FindAll("维刻是编辑器，维刻支持查找。", "维刻", new FindOptions());
        Assert.Equal(2, matches.Count);
    }

    [Fact]
    public void FindAll_RegexZeroWidthMatchesAreSkipped()
    {
        var matches = FindReplaceService.FindAll("bab", "a*", new FindOptions { UseRegex = true });
        Assert.Single(matches);
        Assert.Equal(1, matches[0].Start);
        Assert.Equal(1, matches[0].Length);
    }

    [Fact]
    public void ReplaceAll_InvalidRegexReturnsOriginalText()
    {
        var result = FindReplaceService.ReplaceAll(Sample, "([", "x", new FindOptions { UseRegex = true });
        Assert.Equal(Sample, result);
    }

    [Fact]
    public void FindAll_RegexRespectsCaseSensitivity()
    {
        var sensitive = FindReplaceService.FindAll(Sample, "beta", new FindOptions { UseRegex = true, CaseSensitive = true });
        Assert.Equal(2, sensitive.Count);
        var insensitive = FindReplaceService.FindAll(Sample, "beta", new FindOptions { UseRegex = true });
        Assert.Equal(3, insensitive.Count);
    }

    [Fact]
    public void FindAll_RegexDotDoesNotCrossNewline()
    {
        Assert.Empty(FindReplaceService.FindAll("line1\nline2", "line1.line2", new FindOptions { UseRegex = true }));
        Assert.Single(FindReplaceService.FindAll("line1-line2", "line1.line2", new FindOptions { UseRegex = true }));
    }

    [Fact]
    public void FindAll_CatastrophicBacktrackingTimesOut()
    {
        var matches = FindReplaceService.FindAll(new string('a', 50), @"(a+)+b", new FindOptions { UseRegex = true }, out var error);
        Assert.Empty(matches);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
