using System.Text.RegularExpressions;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

public static partial class MarkdownLinkLocator
{
    [GeneratedRegex(@"!?\[[^\]]*\]\((<[^>]*>|[^)\s]+)(?:\s+""[^""]*"")?\)")]
    private static partial Regex InlineLinkRegex();

    [GeneratedRegex(@"<([^<>\s]+)>")]
    private static partial Regex AutolinkRegex();

    [GeneratedRegex(@"(?:https?://|mailto:)[^\s)>\]""）】]+|www\.[^\s)>\]""）】]+")]
    private static partial Regex BareUrlRegex();

    public static string? FindLinkAtColumn(string line, int column)
    {
        foreach (var (start, end, url) in EnumerateLinks(line))
        {
            if (column >= start && column < end) return url;
        }

        return null;
    }

    public static IReadOnlyList<(int Start, int End, string Url)> EnumerateLinks(string line)
    {
        if (string.IsNullOrEmpty(line)) return [];
        var spans = new List<(int Start, int End, string Url)>();
        foreach (Match match in InlineLinkRegex().Matches(line))
        {
            var urlGroup = match.Groups[1];
            var url = urlGroup.Value;
            if (url.Length > 2 && url.StartsWith('<') && url.EndsWith('>')) url = url[1..^1];
            if (url.Length > 0) spans.Add((match.Index, match.Index + match.Length, url));
        }

        foreach (Match match in AutolinkRegex().Matches(line))
        {
            var url = match.Groups[1].Value;
            if (url.Contains('.') || url.Contains(':')) spans.Add((match.Groups[1].Index, match.Groups[1].Index + match.Groups[1].Length, url));
        }

        foreach (Match match in BareUrlRegex().Matches(line))
        {
            spans.Add((match.Index, match.Index + match.Length, match.Value));
        }

        return spans
            .OrderBy(span => span.Start)
            .GroupBy(span => span.Start)
            .Select(group => group.First())
            .ToList();
    }
}
