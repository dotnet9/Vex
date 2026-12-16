using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Vex.Modules.Workspace.Services;

public sealed record FindMatch(int Start, int Length);

public sealed class FindOptions
{
    public bool CaseSensitive { get; init; }
    public bool WholeWord { get; init; }
    public bool UseRegex { get; init; }
}

public static class FindReplaceService
{
    public static IReadOnlyList<FindMatch> FindAll(string text, string query, FindOptions options)
    {
        var matches = new List<FindMatch>();
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return matches;
        }
        if (options.UseRegex)
        {
            var pattern = options.WholeWord ? @"\b(?:" + query + @")\b" : query;
            try
            {
                var regex = new Regex(pattern,
                    options.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                foreach (Match match in regex.Matches(text))
                {
                    if (match.Length > 0)
                    {
                        matches.Add(new FindMatch(match.Index, match.Length));
                    }
                }
                return matches;
            }
            catch (ArgumentException)
            {
                return matches;
            }
        }
        var comparison = options.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var wordChars = options.WholeWord;
        var index = 0;
        while ((index = text.IndexOf(query, index, comparison)) >= 0)
        {
            var end = index + query.Length;
            if (!wordChars || IsWordBoundary(text, index) && IsWordBoundary(text, end))
            {
                matches.Add(new FindMatch(index, query.Length));
            }
            index = end > index ? end : index + 1;
        }
        return matches;
    }

    public static string ReplaceAll(string text, string query, string replacement, FindOptions options)
    {
        var matches = FindAll(text, query, options);
        if (matches.Count == 0)
        {
            return text;
        }
        if (options.UseRegex)
        {
            var pattern = options.WholeWord ? @"\b(?:" + query + @")\b" : query;
            try
            {
                var regex = new Regex(pattern,
                    options.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                return regex.Replace(text, replacement);
            }
            catch (ArgumentException)
            {
                return text;
            }
        }
        var builder = new System.Text.StringBuilder(text.Length);
        var previous = 0;
        foreach (var match in matches)
        {
            builder.Append(text, previous, match.Start - previous);
            builder.Append(replacement);
            previous = match.Start + match.Length;
        }
        builder.Append(text, previous, text.Length - previous);
        return builder.ToString();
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

    private static bool IsWordBoundary(string text, int position)
    {
        if (position <= 0 || position >= text.Length)
        {
            return true;
        }
        var before = char.IsLetterOrDigit(text[position - 1]) || text[position - 1] == '_';
        var after = char.IsLetterOrDigit(text[position]) || text[position] == '_';
        return before != after;
    }
}
