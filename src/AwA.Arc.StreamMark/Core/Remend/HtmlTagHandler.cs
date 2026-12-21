// Ported from vercel/streamdown packages/remend (src/html-tag-handler.ts), Copyright 2023 Vercel, Inc., Apache-2.0; modified.

namespace StreamMark.Core.Remend;

/// <summary>去掉文本末尾未完成的 HTML 标签（如 <c>text &lt;custom</c> → <c>text</c>）。</summary>
internal static class HtmlTagHandler
{
    private static bool StartsTag(string text, int index) =>
        JsText.At(text, index + 1) is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '/';

    public static string HandleIncompleteHtmlTag(string text)
    {
        // An incomplete tag at the end cannot contain '>', so it must start strictly after the last '>'.
        // Scanning forward with IndexOf('<') is strictly O(N) and avoids regex O(N^2) backtracking.
        var searchFrom = text.LastIndexOf('>') + 1;
        var firstLt = text.IndexOf('<', searchFrom);
        if (firstLt < 0)
        {
            return text;
        }

        // Walk forward until we find a '<' starting a tag name that is not inside code or math:
        // a comparison operator such as \sum_{j<k} must not swallow the rest of the message.
        bool? checkMath = null;

        for (var index = firstLt; index >= 0; index = text.IndexOf('<', index + 1))
        {
            if (!StartsTag(text, index))
            {
                continue;
            }

            if (RemendUtils.IsInsideCodeBlock(text, index))
            {
                continue;
            }

            checkMath ??= TextScan.HasMathDelimiters(text);
            if (checkMath.Value && RemendUtils.IsWithinMathBlock(text, index))
            {
                continue;
            }

            // Strip the incomplete tag and any trailing whitespace before it
            return JsText.TrimEnd(text[..index]);
        }

        return text;
    }
}
