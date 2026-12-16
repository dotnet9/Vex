using System;
using System.Collections.Generic;
using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace Vex.Core.Outline;

public sealed record OutlineItem(int Level, string Title, int Line, int SourceOffset)
{
    public string Number { get; init; } = string.Empty;
}

public static class OutlineService
{
    public static IReadOnlyList<OutlineItem> Extract(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }
        var source = markdown.Replace("\r\n", "\n");
        var frontMatterEnd = FrontMatterEndOffset(source);
        var blocks = MarkdownParser.Parse(source);
        var items = new List<OutlineItem>();
        foreach (var block in blocks)
        {
            if (block is not HeadingBlock heading || heading.Range.Start < frontMatterEnd)
            {
                continue;
            }
            var title = heading.Content.Text.Trim();
            if (title.Length == 0)
            {
                continue;
            }
            items.Add(new OutlineItem(
                Math.Clamp(heading.Level, 1, 6),
                title,
                GetLine(source, heading.Range.Start),
                heading.Range.Start));
        }
        return items;
    }

    private static int FrontMatterEndOffset(string source)
    {
        var lines = source.Split('\n');
        if (lines.Length < 2 || lines[0].TrimEnd() != "---")
        {
            return 0;
        }
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].TrimEnd() is "---" or "...")
            {
                var offset = 0;
                for (var j = 0; j <= i; j++)
                {
                    offset += lines[j].Length + 1;
                }
                return offset;
            }
        }
        return 0;
    }

    public static IReadOnlyList<OutlineItem> WithNumbers(IReadOnlyList<OutlineItem> items)
    {
        if (items.Count == 0)
        {
            return items;
        }
        var counters = new int[6];
        var results = new List<OutlineItem>(items.Count);
        foreach (var item in items)
        {
            var level = Math.Clamp(item.Level, 1, 6);
            counters[level - 1]++;
            Array.Clear(counters, level, 6 - level);
            results.Add(item with { Number = string.Join('.', counters.Take(level)) });
        }
        return results;
    }

    private static int GetLine(string source, int offset)
    {
        var line = 1;
        var limit = Math.Clamp(offset, 0, source.Length);
        for (var i = 0; i < limit; i++)
        {
            if (source[i] == '\n')
            {
                line++;
            }
        }
        return line;
    }
}
