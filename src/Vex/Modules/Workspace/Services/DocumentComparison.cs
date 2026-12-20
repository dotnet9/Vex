using System;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentComparison(int FirstDifference, string Context, string Current, string External)
{
    public static DocumentComparison Create(string current, string external)
    {
        var left = current.ReplaceLineEndings("\n").Split('\n');
        var right = external.ReplaceLineEndings("\n").Split('\n');
        var index = 0;
        while (index < left.Length && index < right.Length && left[index] == right[index]) index++;
        var equal = index == left.Length && index == right.Length;
        var start = Math.Max(0, index - 2);
        return new(equal ? 0 : index + 1, string.Join('\n', left, start, index - start),
            Excerpt(left, index), Excerpt(right, index));
    }

    private static string Excerpt(string[] lines, int index)
    {
        var count = Math.Min(8, lines.Length - index);
        var text = string.Join('\n', lines, index, count);
        return count < lines.Length - index ? text + "\n…" : text;
    }
}
