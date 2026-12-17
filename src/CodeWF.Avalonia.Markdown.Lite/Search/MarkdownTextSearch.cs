using System.Text.RegularExpressions;

namespace CodeWF.Avalonia.Markdown.Search;

public enum MarkdownTextSearchFailure
{
    InvalidRegex,
    TimedOut
}

public readonly record struct MarkdownTextSearchMatch(int Index, int Length, Match? RegexMatch = null);

public static class MarkdownTextSearch
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    public static List<MarkdownTextSearchMatch> FindAll(
        string text,
        string searchText,
        bool matchCase,
        bool wholeWord,
        bool useRegex,
        out MarkdownTextSearchFailure? failure,
        out string? failureDetail)
    {
        failure = null;
        failureDetail = null;
        var matches = new List<MarkdownTextSearchMatch>();
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(searchText))
        {
            return matches;
        }

        if (!useRegex)
        {
            FindLiteralMatches(text, searchText, matchCase, wholeWord, matches);
            return matches;
        }

        var regex = TryCreateRegex(searchText, matchCase, out failure, out failureDetail);
        if (regex is null)
        {
            return matches;
        }

        try
        {
            foreach (Match match in regex.Matches(text))
            {
                if (!match.Success || match.Length == 0)
                {
                    continue;
                }

                if (!wholeWord || IsWholeWordMatch(text, match.Index, match.Length))
                {
                    matches.Add(new MarkdownTextSearchMatch(match.Index, match.Length, match));
                }
            }
        }
        catch (RegexMatchTimeoutException exception)
        {
            matches.Clear();
            failure = MarkdownTextSearchFailure.TimedOut;
            failureDetail = exception.Message;
        }

        return matches;
    }

    private static void FindLiteralMatches(
        string text,
        string searchText,
        bool matchCase,
        bool wholeWord,
        List<MarkdownTextSearchMatch> matches)
    {
        var comparison = matchCase
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        var offset = 0;
        while (offset <= text.Length - searchText.Length)
        {
            var index = text.IndexOf(searchText, offset, comparison);
            if (index < 0)
            {
                break;
            }

            if (!wholeWord || IsWholeWordMatch(text, index, searchText.Length))
            {
                matches.Add(new MarkdownTextSearchMatch(index, searchText.Length));
            }

            offset = index + searchText.Length;
        }
    }

    private static Regex? TryCreateRegex(
        string searchText,
        bool matchCase,
        out MarkdownTextSearchFailure? failure,
        out string? failureDetail)
    {
        failure = null;
        failureDetail = null;
        var options = RegexOptions.Multiline;
        if (!matchCase)
        {
            options |= RegexOptions.IgnoreCase;
        }

        try
        {
            return new Regex(searchText, options, Timeout);
        }
        catch (ArgumentException exception)
        {
            failure = MarkdownTextSearchFailure.InvalidRegex;
            failureDetail = exception.Message;
            return null;
        }
    }

    public static bool IsWholeWordMatch(string text, int index, int length)
    {
        var before = index <= 0 ? '\0' : text[index - 1];
        var afterIndex = index + length;
        var after = afterIndex >= text.Length ? '\0' : text[afterIndex];
        return !IsWordCharacter(before) && !IsWordCharacter(after);
    }

    private static bool IsWordCharacter(char value) =>
        char.IsLetterOrDigit(value) || value == '_';
}
