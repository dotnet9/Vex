using System;
using System.Linq;
using System.Text.RegularExpressions;
using Vex.Core.Models;

namespace Vex.Core.Services;

public sealed partial class MarkdownStatisticsService : IMarkdownStatisticsService
{
    private const int ReadingWordsPerMinute = 400;

    [GeneratedRegex("```[\\s\\S]*?```|~~~[\\s\\S]*?~~~")]
    private static partial Regex FencePattern();

    [GeneratedRegex("(?m)^#{1,6}\\s+\\S")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex("[\\u4e00-\\u9fff\\u3040-\\u30ff\\uac00-\\ud7af]")]
    private static partial Regex CjkPattern();

    [GeneratedRegex("[A-Za-z0-9][A-Za-z0-9'_\\-]*")]
    private static partial Regex LatinWordPattern();

    public MarkdownStatistics Count(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return new MarkdownStatistics(0, 0, 1);
        }

        var lines = markdown.Split('\n');
        var fenceCount = 0;
        var paragraphs = 0;
        var inFence = false;
        var inParagraph = false;
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal))
            {
                if (inFence)
                {
                    inFence = false;
                }
                else
                {
                    inFence = true;
                    fenceCount++;
                }
                inParagraph = false;
                continue;
            }
            if (inFence)
            {
                continue;
            }
            var isBlank = line.Trim().Length == 0;
            var isHeading = line.StartsWith('#');
            if (isBlank || isHeading)
            {
                inParagraph = false;
                continue;
            }
            if (inParagraph is false)
            {
                paragraphs++;
                inParagraph = true;
            }
        }

        var fencedFree = FencePattern().Replace(markdown, string.Empty);
        var prose = Regex.Replace(fencedFree, "<[^>]+>", string.Empty);
        var words = CjkPattern().Matches(prose).Count + LatinWordPattern().Matches(prose).Count;
        var characters = prose.Count(character => !char.IsWhiteSpace(character));
        var headings = HeadingPattern().Matches(markdown).Count;
        var readingMinutes = words == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(words / (double)ReadingWordsPerMinute));

        return new MarkdownStatistics(words, characters, lines.Length, paragraphs, headings, readingMinutes);
    }
}
