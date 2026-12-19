using System;
using System.Collections.Generic;
using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace Vex.Core.Outline;

public sealed record OutlineItem(int Level, string Title, int Line, int SourceOffset)
{
    public string Number { get; init; } = string.Empty;
    public int Chars { get; init; }
    public int Minutes { get; init; }
}

public static class OutlineService
{
    public static IReadOnlyList<OutlineItem> Extract(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }
        var source = markdown;
        var frontMatterEnd = FrontMatterEndOffset(source);
        var blocks = MarkdownParser.Parse(source);
        var items = new List<OutlineItem>();
        var offset = 0;
        var line = 1;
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
            while (offset < heading.Range.Start && offset < source.Length)
            {
                if (source[offset++] == '\n') line++;
            }
            items.Add(new OutlineItem(
                Math.Clamp(heading.Level, 1, 6),
                title,
                line,
                heading.Range.Start));
        }
        var lengths = new int[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            var end = source.Length;
            for (var next = i + 1; next < items.Count; next++)
            {
                if (items[next].Level <= items[i].Level)
                {
                    end = items[next].SourceOffset;
                    break;
                }
            }
            lengths[i] = Math.Max(0, end - items[i].SourceOffset);
        }
        var results = new List<OutlineItem>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var chars = lengths[i];
            results.Add(items[i] with { Chars = chars, Minutes = (int)Math.Round(chars / 400.0) });
        }
        return results;
    }

    private static int FrontMatterEndOffset(string source)
    {
        var lines = source.Split('\n');
        if (lines.Length < 2 || lines[0].TrimEnd().TrimStart('\uFEFF') != "---")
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

    public static OutlineRow[] VisibleRows(IReadOnlyList<OutlineItem> items, string query, IReadOnlySet<string> collapsed, int selected)
    {
        var filter = query.Trim();
        var rows = new List<OutlineRow>(items.Count);
        var hiddenBelow = int.MaxValue;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (filter.Length > 0)
            {
                if (!item.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    && !item.Number.StartsWith(filter, StringComparison.Ordinal)) continue;
            }
            else if (item.Level > hiddenBelow) continue;
            var hasChildren = filter.Length == 0 && i + 1 < items.Count && items[i + 1].Level > item.Level;
            var folded = hasChildren && collapsed.Contains(item.Number);
            hiddenBelow = folded ? item.Level : int.MaxValue;
            rows.Add(new OutlineRow(item, hasChildren, folded, item.SourceOffset == selected));
        }
        return rows.ToArray();
    }
}

public sealed record OutlineRow(OutlineItem Item, bool HasChildren, bool Folded, bool Selected);
