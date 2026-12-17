using CodeWF.Avalonia.Markdown.Search;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownTextSearchTests
{
    [Fact]
    public void FindAll_LiteralFindsAllOccurrencesCaseInsensitiveByDefault()
    {
        var matches = MarkdownTextSearch.FindAll("Cat cat CAT", "cat", matchCase: false, wholeWord: false, useRegex: false, out _, out _);
        Assert.Equal([0, 4, 8], matches.Select(match => match.Index));
        Assert.All(matches, match => Assert.Equal(3, match.Length));
    }

    [Fact]
    public void FindAll_MatchCaseFiltersDifferentlyCasedHits()
    {
        var matches = MarkdownTextSearch.FindAll("Cat cat CAT", "cat", matchCase: true, wholeWord: false, useRegex: false, out _, out _);
        Assert.Equal([4], matches.Select(match => match.Index));
    }

    [Fact]
    public void FindAll_WholeWordRejectsPartialWordHits()
    {
        var matches = MarkdownTextSearch.FindAll("cat scatter cat_cat cat.", "cat", matchCase: false, wholeWord: true, useRegex: false, out _, out _);
        Assert.Equal([0, 20], matches.Select(match => match.Index));
    }

    [Fact]
    public void FindAll_RegexRetainsMatchesForReplacement()
    {
        var matches = MarkdownTextSearch.FindAll("a1 b22", @"([a-z])(\d+)", matchCase: false, wholeWord: false, useRegex: true, out _, out _);
        Assert.Equal(2, matches.Count);
        Assert.Equal("1a", matches[0].RegexMatch!.Result("$2$1"));
        Assert.Equal("22b", matches[1].RegexMatch!.Result("$2$1"));
    }

    [Fact]
    public void FindAll_WholeWordAppliesToRegexMatches()
    {
        var matches = MarkdownTextSearch.FindAll("a1 ba11 a1", @"a\d", matchCase: false, wholeWord: true, useRegex: true, out _, out _);
        Assert.Equal([0, 8], matches.Select(match => match.Index));
    }

    [Fact]
    public void FindAll_InvalidRegexReportsFailureWithNoMatches()
    {
        var matches = MarkdownTextSearch.FindAll("text", "[", matchCase: false, wholeWord: false, useRegex: true, out var failure, out var detail);
        Assert.Empty(matches);
        Assert.Equal(MarkdownTextSearchFailure.InvalidRegex, failure);
        Assert.False(string.IsNullOrWhiteSpace(detail));
    }

    [Fact]
    public void FindAll_CatastrophicRegexTimesOut()
    {
        var matches = MarkdownTextSearch.FindAll(new string('a', 32) + "!", @"^(a+)+$", matchCase: false, wholeWord: false, useRegex: true, out var failure, out var detail);
        Assert.Empty(matches);
        Assert.Equal(MarkdownTextSearchFailure.TimedOut, failure);
        Assert.False(string.IsNullOrWhiteSpace(detail));
    }

    [Fact]
    public void FindAll_ZeroLengthRegexMatchesAreIgnored()
    {
        var matches = MarkdownTextSearch.FindAll("abc", @"^|$", matchCase: false, wholeWord: false, useRegex: true, out _, out _);
        Assert.Empty(matches);
    }

    [Fact]
    public void FindAll_EmptyInputsReturnNoMatches()
    {
        Assert.Empty(MarkdownTextSearch.FindAll(string.Empty, "cat", false, false, false, out _, out _));
        Assert.Empty(MarkdownTextSearch.FindAll("cat cat", string.Empty, false, false, false, out _, out _));
    }
}
