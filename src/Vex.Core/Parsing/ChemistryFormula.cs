using System;
using System.Collections.Generic;
using System.Text;

namespace Vex.Core.Parsing;

public enum ChemInlineKind
{
    Text,
    Subscript,
    Superscript,
}

public sealed record ChemInline(ChemInlineKind Kind, string Text);

public static class ChemistryFormula
{
    public static IReadOnlyList<ChemInline> Parse(string expression)
    {
        var inlines = new List<ChemInline>();
        var index = 0;
        while (index < expression.Length)
        {
            if (char.IsWhiteSpace(expression[index]))
            {
                Append(inlines, ChemInlineKind.Text, " ");
                while (index < expression.Length && char.IsWhiteSpace(expression[index]))
                {
                    index++;
                }

                continue;
            }

            if (TryReadArrow(expression, index, out var arrow, out var label, out var arrowEnd))
            {
                Append(inlines, ChemInlineKind.Text, arrow);
                if (!string.IsNullOrWhiteSpace(label))
                {
                    Append(inlines, ChemInlineKind.Superscript, label);
                }

                index = arrowEnd;
                continue;
            }

            var tokenEnd = FindTokenEnd(expression, index);
            ParseFormulaToken(expression[index..tokenEnd], inlines);
            index = tokenEnd;
        }

        return inlines;
    }

    public static string ToPlainText(string expression)
    {
        var builder = new StringBuilder(expression.Length);
        foreach (var inline in Parse(expression))
        {
            builder.Append(inline.Text);
        }

        return builder.ToString();
    }

    private static int FindTokenEnd(string expression, int start)
    {
        var index = start;
        while (index < expression.Length
               && !char.IsWhiteSpace(expression[index])
               && !StartsWithArrow(expression, index))
        {
            index++;
        }

        return index;
    }

    private static void ParseFormulaToken(string token, List<ChemInline> inlines)
    {
        if (token is "+" or "-" or "=")
        {
            Append(inlines, ChemInlineKind.Text, token);
            return;
        }

        for (var i = 0; i < token.Length; i++)
        {
            var c = token[i];
            if (c == '\\' && token.AsSpan(i).StartsWith(@"\cdot", StringComparison.Ordinal))
            {
                Append(inlines, ChemInlineKind.Text, "\u00b7");
                i += 4;
            }
            else if (char.IsUpper(c))
            {
                var start = i++;
                while (i < token.Length && char.IsLower(token[i]))
                {
                    i++;
                }

                Append(inlines, ChemInlineKind.Text, token[start..i]);
                i--;
            }
            else if (char.IsDigit(c))
            {
                var start = i;
                while (i + 1 < token.Length && char.IsDigit(token[i + 1]))
                {
                    i++;
                }

                var kind = start == 0 ? ChemInlineKind.Text : ChemInlineKind.Subscript;
                Append(inlines, kind, token[start..(i + 1)]);
            }
            else if (c is '^' or '_')
            {
                var value = ReadScriptValue(token, ref i);
                if (!string.IsNullOrEmpty(value))
                {
                    Append(inlines, c == '^' ? ChemInlineKind.Superscript : ChemInlineKind.Subscript, value);
                }
            }
            else if ((c == '+' || c == '-') && i == token.Length - 1 && token.Length > 1)
            {
                Append(inlines, ChemInlineKind.Superscript, c.ToString());
            }
            else
            {
                Append(inlines, ChemInlineKind.Text, c.ToString());
            }
        }
    }

    private static bool TryReadArrow(string text, int start, out string arrow, out string label, out int end)
    {
        arrow = string.Empty;
        label = string.Empty;
        end = start;

        var arrowLength = 0;
        if (text.AsSpan(start).StartsWith("<->", StringComparison.Ordinal))
        {
            arrow = "\u21cc";
            arrowLength = 3;
        }
        else if (text.AsSpan(start).StartsWith("->", StringComparison.Ordinal))
        {
            arrow = "\u2192";
            arrowLength = 2;
        }
        else if (text.AsSpan(start).StartsWith("<-", StringComparison.Ordinal))
        {
            arrow = "\u2190";
            arrowLength = 2;
        }

        if (arrowLength == 0)
        {
            return false;
        }

        end = start + arrowLength;
        if (end < text.Length && text[end] == '[')
        {
            var close = text.IndexOf(']', end + 1);
            if (close > end)
            {
                label = text[(end + 1)..close];
                end = close + 1;
            }
        }

        return true;
    }

    private static bool StartsWithArrow(string text, int index)
    {
        return text.AsSpan(index).StartsWith("<->", StringComparison.Ordinal)
               || text.AsSpan(index).StartsWith("->", StringComparison.Ordinal)
               || text.AsSpan(index).StartsWith("<-", StringComparison.Ordinal);
    }

    private static string ReadScriptValue(string text, ref int index)
    {
        if (index + 1 >= text.Length)
        {
            return string.Empty;
        }

        if (text[index + 1] == '{')
        {
            var end = FindMatchingBrace(text, index + 1);
            if (end > index + 1)
            {
                var value = text[(index + 2)..end];
                index = end;
                return value;
            }
        }

        var start = index + 1;
        var endIndex = start;
        while (endIndex < text.Length && (char.IsLetterOrDigit(text[endIndex]) || text[endIndex] is '+' or '-'))
        {
            endIndex++;
        }

        index = Math.Max(start, endIndex) - 1;
        return text[start..endIndex];
    }

    private static int FindMatchingBrace(string text, int openBraceIndex)
    {
        var depth = 0;
        for (var i = openBraceIndex; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static void Append(List<ChemInline> inlines, ChemInlineKind kind, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (inlines.Count > 0 && inlines[^1].Kind == kind)
        {
            var previous = inlines[^1];
            inlines[^1] = previous with { Text = previous.Text + text };
        }
        else
        {
            inlines.Add(new ChemInline(kind, text));
        }
    }
}
