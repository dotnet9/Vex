using System;
using System.Collections.Generic;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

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
            var afterLink = false;
            for (var s = 0; s < segments.Count && start < end; s++)
            {
                var content = segments[s].Content;
                var text = content?.Text ?? segments[s].Raw ?? string.Empty;
                var spanIndex = 0;
                var run = -1;
                var hit = -1;
                void Finish(int until)
                {
                    if (run < 0) return;
                    if (matches[hit] == current) active = ranges.Count;
                    ranges.Add((new TextPoint(0, block.Key, s, run), new TextPoint(0, block.Key, s, until)));
                    run = -1;
                }
                for (var i = 0; i < text.Length && start < end; i++)
                {
                    if (cursor >= matches.Count || matches[cursor].Start >= origin + end) break;
                    var offset = FindVisibleCharacter(source, start, end, text[i], afterLink);
                    afterLink = content is { Links.Length: > 0 } && EndsLink(content, i, ref spanIndex);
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

    private static bool EndsLink(InlineContent content, int index, ref int spanIndex)
    {
        var spans = content.Spans;
        while (spanIndex < spans.Length && spans[spanIndex].End <= index) spanIndex++;
        if (spanIndex >= spans.Length) return false;
        var span = spans[spanIndex];
        if (span.LinkIndex < 0 || span.End != index + 1 || content.Links[span.LinkIndex].IsAutoLink) return false;
        return spanIndex + 1 == spans.Length || spans[spanIndex + 1].Start != span.End
            || spans[spanIndex + 1].LinkIndex != span.LinkIndex;
    }

    private static int FindVisibleCharacter(string source, int start, int end, char target, bool afterLink)
    {
        for (var index = start; index < end; index++)
        {
            if (afterLink && source[index] == ']' && index + 1 < end && source[index + 1] == '(')
            {
                var depth = 1;
                var finish = -1;
                for (var at = index + 2; at < end; at++)
                {
                    if (source[at] == '\\') { at++; continue; }
                    if (source[at] == '(') depth++;
                    if (source[at] != ')' || --depth != 0) continue;
                    finish = at;
                    break;
                }
                if (finish >= 0)
                {
                    afterLink = false;
                    index = finish;
                    continue;
                }
            }
            if (source[index] == target) return index;
        }
        return -1;
    }
}
