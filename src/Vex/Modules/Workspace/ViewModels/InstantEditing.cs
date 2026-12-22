using System;
using System.Collections.Generic;
using System.Linq;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed record InstantBlock(int Index, int Start, int End, string Kind, string Raw, string Plain, int Level)
{
    public int Line { get; init; }
    public bool? Checked { get; init; }
    public DocumentTable? Table { get; init; }
    public bool IsNestedQuote => Raw.Contains("\n> >") || Raw.TrimStart().StartsWith("> >");
    public bool IsPlainQuote => Kind == "quote" && !IsNestedQuote && Raw.TrimStart().TrimStart('>').Trim() == Plain && IsPlainText;
    public bool IsPlainTask => Checked.HasValue && Raw.Contains('[') && Raw.TrimEnd().EndsWith("] " + Plain, StringComparison.Ordinal) && IsPlainText;
    public bool IsPlainParagraph => Kind == "paragraph" && Raw == Plain && IsPlainText;
    private bool IsPlainText => Plain.AsSpan().IndexOfAny("*_~`[]<>$\\&^=") < 0;
    public bool IsPlainHeading => Kind == "heading" && Level is >= 1 and <= 3
        && Raw.TrimStart('#').Trim() == Plain
        && Plain.AsSpan().IndexOfAny("*_~`[]<>$\\^=&") < 0;
}

public sealed class InstantEditSession(string original, int start, int end)
{
    public string Original => original;
    public int Start => start;

    public string Update(string draft) => string.Concat(original.AsSpan(0, start), draft, original.AsSpan(end));

    public int Translate(int offset, int currentLength) =>
        offset < end ? offset : offset + currentLength - original.Length;
}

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
            var end = block.EndLine < lineStarts.Length
                ? OffsetOf(lineStarts, block.EndLine + 1)
                : markdown.Length;
            while (end > start && markdown[end - 1] is '\r' or '\n')
            {
                end--;
            }
            var raw = markdown[start..end];
            result.Add(new InstantBlock(i, start, end, block.Kind, raw, block.Plain, block.Level)
            {
                Line = block.Line,
                Checked = block.Checked,
                Table = block.Kind == "table" ? DocumentTable.TryParse(raw) : null,
            });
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
            if (markdown[i] == '\n' || markdown[i] == '\r' && (i + 1 == markdown.Length || markdown[i + 1] != '\n'))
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
