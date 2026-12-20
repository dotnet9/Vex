using System.Linq;
using AwAUI;
using StreamMark.AwAUI.Selection;

namespace Vex.Modules.Workspace.Services;

internal static class MarkdownLinkHitTest
{
    internal static (string Url, string Text)? At(ISelectionHost host, Point point)
    {
        foreach (var segment in host.RealizedSegmentsNearY(point.Y))
        {
            if (segment.Element is not { } element) continue;
            var bounds = element.GetBoundingClientRect();
            if (!bounds.Contains(point)) continue;
            var local = new Point(point.X - bounds.X, point.Y - bounds.Y);
            var offset = segment.HitTest(local);
            var key = segment.Key;
            var block = host.GetSnapshot(key.Entry)?.Blocks.FirstOrDefault(item => item.Key == key.BlockKey);
            if (block is null) continue;
            var segments = BlockText.Segments(block, host.Plugins);
            if (key.Segment >= segments.Count || segments[key.Segment].Content is not { } content) continue;
            foreach (var span in content.Spans)
            {
                if (span.LinkIndex < 0 || span.LinkIndex >= content.Links.Length || offset < span.Start || offset > span.End) continue;
                var last = segment.GetCharacterBounds(span.End - 1);
                if (offset == span.End && local.X > last.Right) continue;
                return (content.Links[span.LinkIndex].Url, content.Text.Substring(span.Start, span.Length));
            }
        }
        return null;
    }
}
