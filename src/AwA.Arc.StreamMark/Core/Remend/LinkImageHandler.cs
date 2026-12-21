// Ported from vercel/streamdown packages/remend (src/link-image-handler.ts), Copyright 2023 Vercel, Inc., Apache-2.0; modified.

using static StreamMark.Core.Remend.JsText;

namespace StreamMark.Core.Remend;

/// <summary>处理未完成的链接与图片：用占位 URL 补全，或在 <see cref="LinkMode.TextOnly"/> 下只保留文本。</summary>
internal static class LinkImageHandler
{
    private const string LinkSuffix = "](" + Remend.IncompleteLinkUrl + ")";
    private const string ImageSuffix = "](" + Remend.IncompleteImageUrl + ")";

    // Helper function to handle incomplete URLs in links/images
    private static string? HandleIncompleteUrl(string text, int lastParenIndex, LinkMode linkMode)
    {
        if (IndexOf(text, ')', lastParenIndex + 2) != -1)
        {
            return null;
        }

        // We have an incomplete URL like [text](partial-url
        // Now find the matching opening bracket for the ] before (
        var openBracketIndex = RemendUtils.FindMatchingOpeningBracket(text, lastParenIndex);
        if (openBracketIndex == -1 || RemendUtils.IsInsideCodeBlock(text, openBracketIndex))
        {
            return null;
        }

        // Check if there's a ! before the [
        var isImage = openBracketIndex > 0 && text[openBracketIndex - 1] == '!';
        var startIndex = isImage ? openBracketIndex - 1 : openBracketIndex;

        // Extract everything before this link/image
        var beforeLink = text.AsSpan(0, startIndex);

        // Extract the text between [ and ] (alt text for images, link text for links)
        var altOrLinkText = text.AsSpan(openBracketIndex + 1, lastParenIndex - openBracketIndex - 1);

        if (isImage)
        {
            // For images with incomplete URLs, replace with placeholder marker
            return string.Concat(beforeLink, "![", altOrLinkText, ImageSuffix);
        }

        // For links with incomplete URLs, handle based on linkMode
        if (linkMode == LinkMode.TextOnly)
        {
            return string.Concat(beforeLink, altOrLinkText);
        }
        return string.Concat(beforeLink, "[", altOrLinkText, LinkSuffix);
    }

    // Helper to find the first incomplete [ (for text-only mode) in O(N) using a stack
    // Always returns a valid index since callers guarantee text[maxPos] is an incomplete [
    private static int FindFirstIncompleteBracket(string text, int maxPos)
    {
        var scan = ScanCache.Get(text);
        var openStack = new List<int>(8);
        var imageDepth = 0;

        for (var j = 0; j < maxPos; j++)
        {
            if (scan.Regions[j] != Region.Prose)
            {
                continue;
            }
            var c = text[j];
            if (c == '[')
            {
                if (j > 0 && text[j - 1] == '!' && openStack.Count == 0)
                {
                    imageDepth++;
                }
                else if (imageDepth > 0)
                {
                    imageDepth++;
                }
                else
                {
                    openStack.Add(j);
                }
            }
            else if (c == ']')
            {
                if (imageDepth > 0)
                {
                    imageDepth--;
                }
                else if (openStack.Count > 0)
                {
                    openStack.RemoveAt(openStack.Count - 1);
                    if (openStack.Count == 0 && j + 1 < text.Length && text[j + 1] == '(')
                    {
                        var urlEnd = IndexOf(text, ')', j + 2);
                        if (urlEnd != -1 && urlEnd < maxPos)
                        {
                            j = urlEnd;
                        }
                    }
                }
            }
        }

        // First remaining unclosed '[' on the stack, else maxPos
        return openStack.Count > 0 ? openStack[0] : maxPos;
    }

    // Shared tail of handleIncompleteText for an unclosed [ (or ![) at i
    private static string HealUnclosedBracket(string text, int i, bool isImage, int openIndex, LinkMode linkMode)
    {
        if (isImage)
        {
            // For images with incomplete alt text, replace with placeholder marker
            return string.Concat(text.AsSpan(0, openIndex), "![", text.AsSpan(i + 1), ImageSuffix);
        }

        // For links, handle based on linkMode
        if (linkMode == LinkMode.TextOnly)
        {
            // Find the first incomplete [ and strip just that bracket
            var firstIncomplete = FindFirstIncompleteBracket(text, i);
            return string.Concat(text.AsSpan(0, firstIncomplete), text.AsSpan(firstIncomplete + 1));
        }
        // Preserve the text and close the link with a placeholder URL
        return text + LinkSuffix;
    }

    // One healing step over the trailing incomplete link or image, if any
    private static string HealTrailingLinkOrImage(string text, LinkMode linkMode)
    {
        // Look for patterns like [text]( or ![text]( at the end of text
        // We need to handle nested brackets in the link text

        // Start from the end and look for ]( pattern
        var lastParenIndex = LastIndexOf(text, "](");
        if (lastParenIndex != -1 && !RemendUtils.IsInsideCodeBlock(text, lastParenIndex))
        {
            var result = HandleIncompleteUrl(text, lastParenIndex, linkMode);
            if (result is not null)
            {
                return result;
            }
        }

        // Then check for incomplete link text: [partial-text without closing ]
        // Single-pass O(N) right-to-left suffix-balance scan: closeAvail counts
        // unmatched ']' to the right of the cursor, so a '[' at idx has no matching
        // ']' (FindMatchingClosingBracket(text, idx) == -1) iff closeAvail == 0.
        var span = text.AsSpan();
        var closeAvail = 0;
        var pos = span.Length;
        while (pos > 0)
        {
            var idx = span[..pos].LastIndexOfAny('[', ']');
            if (idx < 0)
            {
                break;
            }
            if (span[idx] == ']')
            {
                closeAvail++;
            }
            else if (closeAvail > 0)
            {
                closeAvail--;
            }
            else if (!RemendUtils.IsInsideCodeBlock(text, idx))
            {
                var isImage = idx > 0 && text[idx - 1] == '!';
                var openIndex = isImage ? idx - 1 : idx;
                return HealUnclosedBracket(text, idx, isImage, openIndex, linkMode);
            }
            pos = idx;
        }

        return text;
    }

    // A pass costs a full rescan of the shortened text, so an adversarial tail
    // of thousands of nested incomplete constructs would turn healing quadratic
    // without a bound. Realistic nesting depth is single digits.
    private const int MaxHealPasses = 32;

    /// <summary>以占位标记保留未完成的链接与图片。</summary>
    public static string HandleIncompleteLinksAndImages(string text, LinkMode linkMode = LinkMode.Protocol)
    {
        var current = text;

        // Removing a trailing incomplete image can expose another incomplete
        // construct that ended immediately before it (an input ending in "![!["
        // heals to "![", which is itself incomplete). Iterate until healed text
        // re-heals to itself, so healing is idempotent. A step that grows the text
        // has completed the construct, and truncating steps strictly shorten,
        // so the loop terminates.
        for (var pass = 0; pass < MaxHealPasses; pass++)
        {
            var next = HealTrailingLinkOrImage(current, linkMode);
            if (next.Length >= current.Length)
            {
                return next;
            }
            current = next;
        }
        return current;
    }
}
