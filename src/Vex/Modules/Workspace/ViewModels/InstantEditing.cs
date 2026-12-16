using System;
using System.Collections.Generic;
using System.Linq;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed record InstantBlock(int Index, int Start, int End, string Kind, string Raw, string Plain, int Level);

public static class InstantEditing
{
    public static IReadOnlyList<InstantBlock> Slice(string markdown)
    {
        var blocks = ChapterMapBlocks.Parse(markdown);
        var lineStarts = ComputeLineStarts(markdown);
        var result = new List<InstantBlock>();
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var start = OffsetOf(lineStarts, block.Line);
            var endLine = Math.Min(block.EndLine, lineStarts.Length);
            var end = endLine > block.Line
                ? Math.Min(OffsetOf(lineStarts, endLine), markdown.Length)
                : Math.Min(start + (block.Raw.Length > 0 ? block.Raw.Length : 0), markdown.Length);
            var raw = markdown[start..end].TrimEnd('\r', '\n');
            result.Add(new InstantBlock(i, start, end, block.Kind, raw, block.Plain, block.Level));
        }
        return result;
    }

    public static string Commit(string markdown, int start, int end, string raw)
    {
        start = Math.Clamp(start, 0, markdown.Length);
        end = Math.Clamp(end, start, markdown.Length);
        var normalized = raw.TrimEnd('\r', '\n');
        return markdown[..start] + normalized + markdown[end..];
    }

    private static int[] ComputeLineStarts(string markdown)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < markdown.Length; i++)
        {
            if (markdown[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }
        return starts.ToArray();
    }

    private static int OffsetOf(int[] lineStarts, int line)
    {
        var index = Math.Clamp(line - 1, 0, lineStarts.Length - 1);
        return lineStarts[index];
    }
}
