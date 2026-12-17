using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vex.Core.Export;

public static class PlatformCopyService
{
    private static readonly Regex ScriptBlock = new("<script\\b[^>]*>.*?</script>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex StyleBlock = new("<style\\b[^>]*>.*?</style>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex EmbedBlock = new("<(iframe|object|embed|button|textarea|input)\\b[^>]*>.*?</\\1>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex UnsafeHandler = new("\\son[a-z]+\\s*=\\s*(\"[^\"]*\"|'[^']*'|[^\\s>]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex UnsafeUrl = new("(href|src)\\s*=\\s*(\"|')\\s*(javascript|vbscript):[^\"']*(\"|')", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex OpeningTag = new("<(h[1-6]|p|blockquote|pre|code|table|th|td|a|img|ul|ol|li|hr|strong|em|del|section|figure|figcaption)(\\s[^>]*)?(/?)>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AnyTag = new("<[^>]+>", RegexOptions.Compiled);

    private static readonly System.Collections.Generic.Dictionary<string, string> InlineStyles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["section"] = "margin:0;max-width:100%;font-size:16px;line-height:1.9;color:#30343b;",
        ["h1"] = "margin:24px 0 16px;font-size:24px;font-weight:600;line-height:1.4;color:#1f2328;",
        ["h2"] = "margin:22px 0 14px;font-size:20px;font-weight:600;line-height:1.4;color:#1f2328;",
        ["h3"] = "margin:20px 0 12px;font-size:17px;font-weight:600;line-height:1.4;color:#1f2328;",
        ["h4"] = "margin:18px 0 10px;font-size:15px;font-weight:600;color:#1f2328;",
        ["h5"] = "margin:16px 0 10px;font-size:14px;font-weight:600;color:#1f2328;",
        ["h6"] = "margin:16px 0 10px;font-size:13px;font-weight:600;color:#1f2328;",
        ["p"] = "margin:0 0 16px;",
        ["blockquote"] = "margin:0 0 16px;padding:8px 16px;border-left:3px solid #d9dfe3;background:#f7f7f8;color:#6b7280;",
        ["pre"] = "white-space:pre-wrap;background:#f5f6f7;padding:16px;border-radius:6px;overflow-wrap:anywhere;",
        ["code"] = "font-family:Consolas,monospace;background:#f0f0f2;padding:2px 4px;border-radius:4px;",
        ["table"] = "width:100%;border-collapse:collapse;margin:0 0 16px;",
        ["th"] = "border:1px solid #d9dfe3;padding:8px 12px;background:#f7f7f8;text-align:left;",
        ["td"] = "border:1px solid #d9dfe3;padding:8px 12px;",
        ["a"] = "color:#24766b;text-decoration:none;",
        ["img"] = "max-width:100%;height:auto;",
        ["ul"] = "margin:0 0 16px;padding-left:24px;list-style-type:disc;",
        ["ol"] = "margin:0 0 16px;padding-left:24px;list-style-type:decimal;",
        ["li"] = "margin:0 0 6px;",
        ["hr"] = "border:none;border-top:1px solid #d9dfe3;margin:24px 0;",
        ["strong"] = "font-weight:600;",
        ["em"] = "font-style:italic;",
        ["del"] = "text-decoration:line-through;",
        ["figure"] = "margin:0 0 16px;",
        ["figcaption"] = "font-size:12px;color:#6b7280;text-align:center;",
    };

    public static string BuildHtml(string markdown)
    {
        var body = Sanitize(ExportService.RenderBodyHtml(markdown));
        var inlined = InlineStyles.Aggregate(body, (current, style) =>
            OpeningTag.Replace(current, match => ApplyStyle(match, style.Key, style.Value)));
        return "<section style=\"margin:0;max-width:100%;font-size:16px;line-height:1.9;color:#30343b;\">" + inlined + "</section>";
    }

    public static string BuildPlain(string markdown)
    {
        var body = Sanitize(ExportService.RenderBodyHtml(markdown));
        var text = AnyTag.Replace(body, string.Empty)
            .Replace("&nbsp;", " ")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&")
            .Replace("&quot;", "\"");
        return Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
    }

    private static string Sanitize(string html)
    {
        var cleaned = ScriptBlock.Replace(html, string.Empty);
        cleaned = StyleBlock.Replace(cleaned, string.Empty);
        cleaned = EmbedBlock.Replace(cleaned, string.Empty);
        cleaned = UnsafeHandler.Replace(cleaned, string.Empty);
        return UnsafeUrl.Replace(cleaned, string.Empty);
    }

    private static string ApplyStyle(Match match, string tagName, string style)
    {
        if (!string.Equals(match.Groups[1].Value, tagName, StringComparison.OrdinalIgnoreCase))
        {
            return match.Value;
        }
        var attributes = match.Groups[2].Value;
        const string styleAttributeName = "style=";
        var index = attributes.IndexOf(styleAttributeName, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            var quoteIndex = index + styleAttributeName.Length;
            if (quoteIndex < attributes.Length)
            {
                var quote = attributes[quoteIndex];
                var existing = attributes[(quoteIndex + 1)..];
                var closing = existing.LastIndexOf(quote);
                if (closing >= 0)
                {
                    var merged = existing[..closing].TrimEnd().TrimEnd(';') + ";" + style;
                    return "<" + tagName + attributes[..quoteIndex] + quote + merged + quote + existing[closing..] + match.Groups[3].Value + ">";
                }
            }
            return match.Value;
        }
        return "<" + tagName + " style=\"" + style + "\"" + attributes + match.Groups[3].Value + ">";
    }
}
