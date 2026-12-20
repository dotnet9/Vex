using System;

namespace Vex.Modules.Workspace.Services;

public static class MarkdownTyping
{
    public static (string Text, int Caret)? Pair(string before, string input, int caret)
    {
        if (input.Length != before.Length + 1 || caret < 1 || caret > input.Length) return null;
        var open = input[caret - 1];
        var next = caret < input.Length ? input[caret] : '\0';
        var previous = caret >= 2 ? input[caret - 2] : '\0';
        if (previous == '\\') return null;
        var close = open switch
        {
            '(' => ')', '[' => ']', '{' => '}', '（' => '）', '【' => '】',
            '「' => '」', '“' => '”', '‘' => '’', '"' or '\'' => open, _ => '\0'
        };
        var skip = open == next && ")]}）】」”’\"'".Contains(open);
        if (!skip && (close == '\0' || char.IsLetterOrDigit(next)
            || open is '"' or '\'' && char.IsLetterOrDigit(previous))) return null;
        if (!input.AsSpan(0, caret - 1).SequenceEqual(before.AsSpan(0, caret - 1))
            || !input.AsSpan(caret).SequenceEqual(before.AsSpan(caret - 1))) return null;
        return (skip ? before : input.Insert(caret, close.ToString()), caret);
    }
}
