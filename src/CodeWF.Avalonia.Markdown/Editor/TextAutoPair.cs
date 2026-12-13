using System.Collections.Generic;
using System.Linq;

namespace CodeWF.Avalonia.Markdown.Editor;

public sealed class TextAutoPairOptions
{
        public IReadOnlyDictionary<string, string> Pairs { get; init; } = DefaultPairs;

        public IReadOnlySet<string> WrapSelectionKeys { get; init; } = DefaultWrapKeys;

        public bool SkipExistingClosing { get; init; } = true;

        public bool DeleteEmptyPairOnBackspace { get; init; } = true;

    public static readonly IReadOnlyDictionary<string, string> DefaultPairs =
        new Dictionary<string, string>
        {
            
            
            ["("] = ")",
            ["["] = "]",
            ["{"] = "}",
            ["\""] = "\"",
            ["'"] = "'",
            ["$"] = "$",
            ["（"] = "）",
            ["【"] = "】",
            ["《"] = "》",
            ["“"] = "”",
        };

    public static readonly IReadOnlySet<string> DefaultWrapKeys =
        new HashSet<string> { "(", "[", "{", "\"", "'", "$", "（", "【", "《", "“" };
}

public readonly record struct TextAutoPairResult(
    int Start,
    int Length,
    string Text,
    int CaretOffset);

public static class TextAutoPair
{
        public static TextAutoPairResult? HandleTextInput(
        string? text,
        int selectionStart,
        int selectionLength,
        string? input,
        TextAutoPairOptions? options = null)
    {
        var source = text ?? string.Empty;
        return HandleTextInput(source.Length, selectionStart, selectionLength, input,
            index => source[index], (start, length) => source.Substring(start, length), options);
    }

    public static TextAutoPairResult? HandleTextInput(
        int textLength,
        int selectionStart,
        int selectionLength,
        string? input,
        Func<int, char> charAt,
        Func<int, int, string> getText,
        TextAutoPairOptions? options = null)
    {
        if (string.IsNullOrEmpty(input))
        {
            return null;
        }

        options ??= new TextAutoPairOptions();
        var start = Clamp(selectionStart, 0, textLength);
        var length = Clamp(selectionLength, 0, textLength - start);

        if (input.Length == 1 && IsEmphasisMarker(input[0]))
        {
            var marker = input[0];
            if (length > 0)
            {
                var selected = getText(start, length);
                var pair = new string(marker, 2);
                return new TextAutoPairResult(start, length, pair + selected + pair, start + pair.Length + selected.Length + pair.Length);
            }
            if (start > 0 && charAt(start - 1) == marker && (start < 2 || charAt(start - 2) != marker)
                && (start >= textLength || charAt(start) != marker))
            {
                return new TextAutoPairResult(start - 1, 1, new string(marker, 4), start + 1);
            }
            if (start < textLength && charAt(start) == marker)
            {
                return new TextAutoPairResult(start, 0, string.Empty, start + 1);
            }
            return null;
        }

        
        if (length > 0
            && options.Pairs.TryGetValue(input, out var wrapping)
            && options.WrapSelectionKeys.Contains(input))
        {
            var selected = getText(start, length);
            return new TextAutoPairResult(start, length, input + selected + wrapping, start + input.Length + selected.Length + wrapping.Length);
        }

        
        if (length == 0
            && options.SkipExistingClosing
            && IsClosingKey(input, options)
            && start < textLength
            && charAt(start).ToString() == input)
        {
            return new TextAutoPairResult(start, 0, string.Empty, start + input.Length);
        }

        
        if (length == 0 && options.Pairs.TryGetValue(input, out var closing))
        {
            return new TextAutoPairResult(start, 0, input + closing, start + input.Length);
        }

        return null;
    }

        public static TextAutoPairResult? HandleBackspace(
        string? text,
        int selectionStart,
        int selectionLength,
        TextAutoPairOptions? options = null)
    {
        var source = text ?? string.Empty;
        return HandleBackspace(source.Length, selectionStart, selectionLength,
            index => source[index], options);
    }

    public static TextAutoPairResult? HandleBackspace(
        int textLength,
        int selectionStart,
        int selectionLength,
        Func<int, char> charAt,
        TextAutoPairOptions? options = null)
    {
        options ??= new TextAutoPairOptions();
        if (!options.DeleteEmptyPairOnBackspace)
        {
            return null;
        }

        var start = Clamp(selectionStart, 0, textLength);
        var length = Clamp(selectionLength, 0, textLength - start);

        
        if (length > 0 || start <= 0 || start >= textLength)
        {
            return null;
        }

        if (IsEmphasisMarker(charAt(start - 1)))
        {
            var marker = charAt(start - 1);
            return start >= 2 && start + 1 < textLength
                && charAt(start - 2) == marker && charAt(start) == marker && charAt(start + 1) == marker
                ? new TextAutoPairResult(start - 2, 4, string.Empty, start - 2)
                : null;
        }

        var left = charAt(start - 1).ToString();
        var right = charAt(start).ToString();
        return options.Pairs.TryGetValue(left, out var closing) && closing == right
            ? new TextAutoPairResult(start - 1, 2, string.Empty, start - 1)
            : null;
    }

    private static bool IsEmphasisMarker(char value) => value is '*' or '_' or '~';

    private static bool IsClosingKey(string input, TextAutoPairOptions options) =>
        options.Pairs.Values.Contains(input);

    private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
}
