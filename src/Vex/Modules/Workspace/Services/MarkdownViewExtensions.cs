using System;
using System.Collections.Generic;
using System.Text;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal static class MarkdownViewExtensions
{
    public static int? FirstVisibleSourceOffset(this MarkdownView view)
    {
        if (view.CaptureAnchor() is not { } anchor) return null;
        if (anchor.Segment >= 0)
        {
            var point = new TextPoint(0, anchor.BlockKey, anchor.Segment, anchor.Offset);
            if (view.GetSourceRange(point) is { } range) return range.Start;
        }
        if (view.Snapshot is { } snapshot)
        {
            foreach (var block in snapshot.Blocks)
            {
                if (block.Key == anchor.BlockKey) return block.Range.Start;
            }
        }
        return null;
    }

    public static string PlainText(IEnumerable<MarkdownBlock> blocks, PluginRegistry? plugins)
    {
        var sb = new StringBuilder();
        var first = true;
        foreach (var block in blocks)
        {
            var segments = BlockText.Segments(block, plugins);
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment.Length == 0) continue;
                if (!first) sb.Append(i == 0 ? "\n\n" : segment.Separator);
                sb.Append(segment.Prefix);
                sb.Append(segment.Slice(0, segment.Length, component => plugins?.FindInlineComponent(component.Value)?.ToPlainText(component)));
                first = false;
            }
        }
        return sb.ToString();
    }
}
