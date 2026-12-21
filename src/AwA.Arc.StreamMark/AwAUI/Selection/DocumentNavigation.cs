using StreamMark.Core.Model;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Selection;

public sealed record OutlineItem(TextPoint Target, int Level, string Text, string? Id);

public static class DocumentNavigation
{
    public static List<OutlineItem> Outline(DocumentSnapshot snapshot, int entry, Plugins.PluginRegistry? plugins = null)
    {
        var items = new List<OutlineItem>();
        foreach (var top in snapshot.Blocks)
        {
            foreach (var heading in Descendants(top).OfType<HeadingBlock>())
            {
                if (SegmentOf(top, heading, plugins) is { } segment)
                {
                    items.Add(new OutlineItem(new TextPoint(entry, top.Key, segment, 0), heading.Level, BlockText.PlainText(heading.Content), heading.Id));
                }
            }
        }
        return items;
    }

    public static TextPoint? ResolveAnchor(DocumentSnapshot snapshot, int entry, string url, Plugins.PluginRegistry? plugins = null)
    {
        if (!url.StartsWith('#') || url.Length < 2) return null;
        var anchor = Uri.UnescapeDataString(url[1..]);
        if (anchor.StartsWith("fn:", StringComparison.Ordinal))
        {
            var label = anchor[3..];
            foreach (var top in snapshot.Blocks)
            {
                if (top is FootnotesBlock footnotes)
                {
                    foreach (var footnote in footnotes.Footnotes)
                    {
                        if ((footnote.Label == label || footnote.Label == "^" + label || "^" + footnote.Label == label)
                            && footnote.Children.Length > 0 && SegmentOf(top, footnote.Children[0], plugins) is { } segment)
                        {
                            return new TextPoint(entry, top.Key, segment, 0);
                        }
                    }
                }
            }
            return null;
        }
        var outline = Outline(snapshot, entry, plugins);
        var match = outline.FirstOrDefault(o => string.Equals(o.Id, anchor, StringComparison.OrdinalIgnoreCase))
                    ?? outline.FirstOrDefault(o => string.Equals(Slug(o.Text), Slug(anchor), StringComparison.OrdinalIgnoreCase));
        return match?.Target;
    }

    public static SourceTarget? ResolveSourceOffset(DocumentSnapshot snapshot, int entry, int offset, Plugins.PluginRegistry? plugins = null)
    {
        if (snapshot.Count == 0 || offset < 0 || offset > snapshot.SourceLength) return null;
        int low = 0, high = snapshot.Count - 1, found = -1;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (snapshot[mid].Range.Start <= offset)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }
        if (found >= 0 && Contains(snapshot[found].Range, offset))
        {
            var top = snapshot[found];
            var (block, range) = Locate(top, offset);
            var segment = SegmentOf(top, block, plugins) ?? 0;
            return new SourceTarget(new TextPoint(entry, top.Key, segment, 0), range, SourcePrecision.Block);
        }
        var nearest = snapshot[Math.Min(found + 1, snapshot.Count - 1)];
        return new SourceTarget(new TextPoint(entry, nearest.Key, 0, 0), nearest.Range, SourcePrecision.Nearest);
    }

    public static SourceRange? SourceRangeOf(DocumentSnapshot snapshot, TextPoint point, Plugins.PluginRegistry? plugins = null)
    {
        MarkdownBlock? top = null;
        for (var i = 0; i < snapshot.Count; i++)
        {
            if (snapshot[i].Key == point.BlockKey)
            {
                top = snapshot[i];
                break;
            }
        }
        if (top is null) return null;
        var result = top.Range;
        if (point.Segment >= 0)
        {
            foreach (var block in Descendants(top))
            {
                if (SegmentOf(top, block, plugins) is { } first
                    && point.Segment >= first && point.Segment < first + BlockText.Segments(block, plugins).Count
                    && block.Range.Length > 0)
                {
                    result = block.Range;
                }
            }
        }
        return result;
    }

    private static bool Contains(SourceRange range, int offset) => range.Length > 0 && offset >= range.Start && offset < range.End;

    private static (MarkdownBlock Block, SourceRange Range) Locate(MarkdownBlock top, int offset)
    {
        var current = top;
        var range = top.Range;
        while (true)
        {
            if (current is ListBlock list)
            {
                var item = list.Items.FirstOrDefault(i => Contains(i.Range, offset));
                if (item is null || item.Children.Length == 0) return (current, range);
                var inner = item.Children.FirstOrDefault(c => Contains(c.Range, offset));
                if (inner is null) return (item.Children[0], item.Range);
                current = inner;
                range = inner.Range;
                continue;
            }
            IEnumerable<MarkdownBlock> children = current switch
            {
                HtmlBoxBlock box => box.Children,
                QuoteBlock quote => quote.Children,
                AlertBlock alert => alert.Children,
                ComponentBlock component => component.Children,
                CustomContainerBlock container => container.Children,
                _ => [],
            };
            var next = children.FirstOrDefault(c => Contains(c.Range, offset));
            if (next is null) return (current, range);
            current = next;
            range = next.Range;
        }
    }

    public static string Slug(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length);
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') sb.Append(c);
            else if (char.IsWhiteSpace(c)) sb.Append('-');
        }
        return sb.ToString();
    }

    private static IEnumerable<MarkdownBlock> Descendants(MarkdownBlock block)
    {
        yield return block;
        IEnumerable<MarkdownBlock> children = block switch
        {
            HtmlBoxBlock box => box.Children,
            QuoteBlock quote => quote.Children,
            AlertBlock alert => alert.Children,
            ComponentBlock component => component.Children,
            CustomContainerBlock container => container.Children,
            ListBlock list => list.Items.SelectMany(i => i.Children),
            _ => [],
        };
        foreach (var child in children)
        {
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static int? SegmentOf(MarkdownBlock top, MarkdownBlock target, Plugins.PluginRegistry? plugins)
    {
        var targetSegments = BlockText.Segments(target, plugins);
        if (targetSegments.Count == 0) return null;
        var first = targetSegments[0];
        var segments = BlockText.Segments(top, plugins);
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            if (first.Content is not null ? ReferenceEquals(segment.Content, first.Content) : ReferenceEquals(segment.Raw, first.Raw))
            {
                return i;
            }
        }
        return null;
    }
}
