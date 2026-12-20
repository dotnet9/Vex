using System;
using System.Collections.Generic;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;

namespace Vex.Modules.Workspace.Services;

internal static class RenderedFindHighlights
{
    internal static void Apply(MarkdownView view, string source, int origin, IReadOnlyList<FindMatch> matches, FindMatch? current)
    {
        if (matches.Count == 0 || view.Snapshot is not { } snapshot)
        {
            view.Selection.ClearHighlights();
            return;
        }
        var ranges = new List<(TextPoint Start, TextPoint End)>();
        var active = -1;
        var cursor = 0;
        foreach (var block in snapshot.Blocks)
        {
            var start = block.Range.Start;
            var end = Math.Min(source.Length, block.Range.End);
            while (cursor < matches.Count && matches[cursor].Start + matches[cursor].Length <= origin + start) cursor++;
            if (cursor >= matches.Count) break;
            if (start < 0 || start >= end || matches[cursor].Start >= origin + end) continue;
            var segments = BlockText.Segments(block, ((ISelectionHost)view).Plugins);
            for (var s = 0; s < segments.Count && start < end; s++)
            {
                var text = segments[s].Content?.Text ?? segments[s].Raw ?? string.Empty;
                var run = -1;
                var hit = -1;
                void Finish(int until)
                {
                    if (run < 0) return;
                    if (matches[hit] == current) active = ranges.Count;
                    ranges.Add((new TextPoint(0, block.Key, s, run), new TextPoint(0, block.Key, s, until)));
                    run = -1;
                }
                for (var i = 0; i < text.Length; i++)
                {
                    if (start + 1 < end && source[start] == ']' && source[start + 1] == '(')
                    {
                        var close = source.IndexOf(')', start + 2, end - start - 2);
                        if (close >= 0) start = close + 1;
                    }
                    var offset = source.IndexOf(text[i], start, end - start);
                    if (offset < 0) { Finish(i); continue; }
                    start = offset + 1;
                    var absolute = origin + offset;
                    while (cursor < matches.Count && matches[cursor].Start + matches[cursor].Length <= absolute) cursor++;
                    if (hit != cursor) Finish(i);
                    if (cursor >= matches.Count) break;
                    if (matches[cursor].Start <= absolute && run < 0)
                    {
                        hit = cursor;
                        run = i;
                    }
                }
                Finish(text.Length);
            }
        }
        view.Selection.SetHighlights(ranges, active);
    }
}
