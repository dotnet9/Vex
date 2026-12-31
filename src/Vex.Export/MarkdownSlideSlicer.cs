using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Vex.Export;

public sealed record MarkdownSlide(int Index, string Title, string Content);

public static class MarkdownSlideSlicer
{
    private static readonly Regex AtxHeading = new("^#{1,6}\\s+(.+?)\\s*#*\\s*$", RegexOptions.Compiled);
    private static readonly Regex InlineMarkers = new("\\*\\*|\\*|__|_|`", RegexOptions.Compiled);
    private static readonly Regex Links = new("\\[([^\\]]*)]\\(([^)]*)\\)", RegexOptions.Compiled);

    public static IReadOnlyList<MarkdownSlide> Create(string markdown, string fallbackTitle)
    {
        var body = StripFrontMatter(markdown ?? string.Empty);
        var lines = body.Replace("\r\n", "\n").Split('\n');
        var starts = new int[lines.Length + 1];
        var offset = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            starts[i] = offset;
            offset += lines[i].Length + 1;
        }
        starts[lines.Length] = Math.Min(offset, body.Length);
        var slides = new List<(int Start, int End, string? Title)>();
        var slideStart = 0;
        string? title = null;
        var fence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```") || trimmed.StartsWith("~~~"))
            {
                fence = !fence;
                continue;
            }
            if (fence || trimmed.Length == 0) continue;
            if (AtxHeading.Match(trimmed) is { Success: true } heading)
            {
                AppendSlide(slides, body, slideStart, starts[i], title);
                slideStart = starts[i];
                title = PlainTitle(heading.Groups[1].Value);
                continue;
            }
            if (!IsRule(trimmed)) continue;
            var previous = i > 0 ? lines[i - 1].Trim() : string.Empty;
            if (previous.Length > 0 && !IsRule(previous) && !AtxHeading.IsMatch(previous))
            {
                AppendSlide(slides, body, slideStart, starts[i - 1], title);
                slideStart = starts[i - 1];
                title = PlainTitle(previous);
            }
            else
            {
                AppendSlide(slides, body, slideStart, starts[i], title);
                slideStart = Math.Min(starts[i] + line.Length + 1, body.Length);
                title = null;
            }
        }
        AppendSlide(slides, body, slideStart, body.Length, title);
        if (slides.Count == 0)
        {
            return [new MarkdownSlide(0, fallbackTitle, body.Trim())];
        }
        var result = new List<MarkdownSlide>();
        foreach (var (start, end, slideTitle) in slides)
        {
            var content = body[start..end].Trim('\r', '\n', ' ', '\t');
            if (content.Length == 0 && slideTitle is null) continue;
            result.Add(new MarkdownSlide(result.Count, slideTitle ?? (result.Count == 0 ? fallbackTitle : string.Empty), content));
        }
        if (result.Count == 0)
        {
            return [new MarkdownSlide(0, fallbackTitle, body.Trim())];
        }
        return result;
    }

    private static void AppendSlide(List<(int Start, int End, string? Title)> slides, string body, int start, int end, string? title)
    {
        var sliceEnd = Math.Max(start, end);
        if (slides.Count > 0 || title is not null || body[start..sliceEnd].Trim().Length > 0)
        {
            slides.Add((start, sliceEnd, title));
        }
    }

    public static string StripFrontMatter(string markdown)
    {
        var normalized = markdown.Replace("\r\n", "\n");
        var lines = normalized.Split('\n');
        if (lines.Length < 2 || lines[0].TrimEnd() != "---") return markdown;
        for (var i = 1; i < lines.Length; i++)
        {
            var closing = lines[i].TrimEnd();
            if (closing != "---" && closing != "...") continue;
            return i + 1 < lines.Length ? string.Join('\n', lines[(i + 1)..]) : string.Empty;
        }
        return markdown;
    }

    private static bool IsRule(string trimmed)
    {
        if (trimmed.Length < 3) return false;
        foreach (var marker in new[] { '-', '*', '_' })
        {
            if (trimmed[0] != marker) continue;
            foreach (var ch in trimmed)
            {
                if (ch != marker && ch != ' ') return false;
            }
            return true;
        }
        return false;
    }

    private static string PlainTitle(string raw)
    {
        var text = Links.Replace(raw, "$1");
        text = InlineMarkers.Replace(text, string.Empty);
        return text.Trim().Trim('"', '\'');
    }
}
