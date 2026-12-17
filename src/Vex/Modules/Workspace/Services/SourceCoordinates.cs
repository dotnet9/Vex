using System;

namespace Vex.Modules.Workspace.Services;

public static class SourceCoordinates
{
    public static int Offset(string text, int line, int column)
    {
        var start = 0;
        while (--line > 0)
        {
            var next = text.IndexOf('\n', start);
            if (next < 0) return text.Length;
            start = next + 1;
        }
        var end = text.IndexOf('\n', start);
        if (end < 0) end = text.Length;
        if (end > start && text[end - 1] == '\r') end--;
        return start + Math.Clamp(column - 1, 0, end - start);
    }

    public static (int Line, int Column) Position(string text, int offset)
    {
        var prefix = text.AsSpan(0, Math.Clamp(offset, 0, text.Length));
        return (prefix.Count('\n') + 1, prefix.Length - prefix.LastIndexOf('\n'));
    }
}
