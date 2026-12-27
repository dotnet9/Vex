using System;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentComparison(int FirstDifference, int ContextStart, string[] ContextLines, string[] CurrentLines, string[] ExternalLines)
{
    public static DocumentComparison Create(string current, string external)
    {
        var left = current.ReplaceLineEndings("\n").Split('\n');
        var right = external.ReplaceLineEndings("\n").Split('\n');
        var index = 0;
        while (index < left.Length && index < right.Length && left[index] == right[index]) index++;
        var equal = index == left.Length && index == right.Length;
        var start = Math.Max(0, index - 2);
        return new(equal ? 0 : index + 1, start, new ArraySegment<string>(left, start, index - start).ToArray(),
            Rest(left, index), Rest(right, index));
    }

    private static string[] Rest(string[] lines, int index)
    {
        var count = lines.Length - index;
        if (count == 1 && lines[index].Length == 0) return [];
        if (count > 1 && lines[^1].Length == 0) count--;
        return new ArraySegment<string>(lines, index, count).ToArray();
    }
}
