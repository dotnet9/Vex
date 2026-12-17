using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Vex.Modules.Workspace.Services;

public sealed record FindMatch(int Start, int Length)
{
    internal Match? Capture { get; init; }
    public string Expand(string replacement) => Capture?.Result(replacement) ?? replacement;
}

public sealed class FindOptions
{
    public bool CaseSensitive { get; init; }
    public bool WholeWord { get; init; }
    public bool UseRegex { get; init; }
}

public static class FindReplaceService
{
    public static IReadOnlyList<FindMatch> FindAll(string text, string query, FindOptions options) =>
        FindAll(text, query, options, out _);

    public static IReadOnlyList<FindMatch> FindAll(string text, string query, FindOptions options, out string? error)
    {
        error = null;
        if (string.IsNullOrEmpty(query)) return [];
        var matches = new List<FindMatch>();
        if (!options.UseRegex && !options.WholeWord)
        {
            var comparison = options.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var index = 0;
            while ((index = text.IndexOf(query, index, comparison)) >= 0)
            {
                matches.Add(new FindMatch(index, query.Length));
                index += query.Length;
            }
            return matches;
        }
        var pattern = options.UseRegex ? query : Regex.Escape(query);
        if (options.WholeWord) pattern = @"(?<![\p{L}\p{N}\p{M}_])(?:" + pattern + @")(?![\p{L}\p{N}\p{M}_])";
        try
        {
            var regex = new Regex(pattern, RegexOptions.CultureInvariant |
                (options.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase), TimeSpan.FromMilliseconds(200));
            foreach (Match match in regex.Matches(text))
            {
                if (match.Length != 0)
                    matches.Add(new FindMatch(match.Index, match.Length) { Capture = options.UseRegex ? match : null });
            }
            return matches;
        }
        catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Find] {exception.GetType().Name}");
            error = exception.Message;
            return [];
        }
    }

    public static string ReplaceAll(string text, string query, string replacement, FindOptions options) =>
        ReplaceAll(text, FindAll(text, query, options), replacement);

    public static string ReplaceAll(string text, IReadOnlyList<FindMatch> matches, string replacement)
    {
        if (matches.Count == 0) return text;
        var builder = new System.Text.StringBuilder(text.Length);
        var previous = 0;
        foreach (var match in matches)
        {
            builder.Append(text, previous, match.Start - previous);
            builder.Append(match.Expand(replacement));
            previous = match.Start + match.Length;
        }
        return builder.Append(text, previous, text.Length - previous).ToString();
    }
    public static int NextIndex(IReadOnlyList<FindMatch> matches, int currentPosition, bool backwards)
    {
        if (matches.Count == 0)
        {
            return -1;
        }
        if (backwards)
        {
            for (var index = matches.Count - 1; index >= 0; index--)
            {
                if (matches[index].Start < currentPosition)
                {
                    return index;
                }
            }
            return matches.Count - 1;
        }
        for (var index = 0; index < matches.Count; index++)
        {
            if (matches[index].Start + matches[index].Length > currentPosition)
            {
                return index;
            }
        }
        return 0;
    }

}
