using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vex.Core.Export;

public enum SocialCopyTarget
{
    Wechat,
    Zhihu,
    Juejin,
}

public sealed record SocialCopyProfile(
    SocialCopyTarget Target,
    string TargetName,
    int ContentWidth,
    bool AppendSuffix,
    string SuffixLinkText,
    string SuffixLinkUrl);

public static class SocialCopyProfiles
{
    public static readonly SocialCopyProfile Wechat = new(
        SocialCopyTarget.Wechat, "wechat", 760, false, "维刻 Vex", "https://github.com/dotnet9/Vex");

    public static readonly SocialCopyProfile Zhihu = new(
        SocialCopyTarget.Zhihu, "zhihu", 740, false, "维刻 Vex", "https://github.com/dotnet9/Vex");

    public static readonly SocialCopyProfile Juejin = Zhihu with
    {
        Target = SocialCopyTarget.Juejin,
        TargetName = "juejin",
        ContentWidth = 820,
        AppendSuffix = true,
    };

    public static SocialCopyProfile Resolve(SocialCopyTarget target) => target switch
        {
            SocialCopyTarget.Wechat => Wechat,
            SocialCopyTarget.Zhihu => Zhihu,
            SocialCopyTarget.Juejin => Juejin,
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };

    public static bool TryResolve(string? targetName, out SocialCopyProfile profile)
    {
        profile = Resolve(targetName);
        return targetName?.Trim().ToLowerInvariant() switch
        {
            "wechat" or "weixin" or "mp-weixin" or "微信公众号" => true,
            "zhihu" or "知乎" => true,
            "juejin" or "稀土掘金" => true,
            _ => false,
        };
    }

    public static SocialCopyProfile Resolve(string? targetName)
    {
        return targetName?.Trim().ToLowerInvariant() switch
        {
            "wechat" or "weixin" or "mp-weixin" or "微信公众号" => Wechat,
            "juejin" or "稀土掘金" => Juejin,
            _ => Zhihu,
        };
    }
}

public static class PlatformCopyService
{
    private static readonly Regex ScriptBlock = new("<script\\b[^>]*>.*?</script>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex StyleBlock = new("<style\\b[^>]*>.*?</style>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex EmbedBlock = new("<(iframe|object|embed|button|textarea|input)\\b[^>]*>.*?</\\1>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex UnsafeHandler = new("\\son[a-z]+\\s*=\\s*(\"[^\"]*\"|'[^']*'|[^\\s>]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex UnsafeUrl = new("(href|src)\\s*=\\s*(\"|')\\s*(javascript|vbscript):[^\"']*(\"|')", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex OpeningTag = new("<(h[1-6]|p|blockquote|pre|code|table|th|td|a|img|ul|ol|li|hr|strong|em|del|section|figure|figcaption)(\\s[^>]*)?(/?)>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AnyTag = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex ExternalAnchor = new("<a\\s+[^>]*href=\"(https?://[^\"]+)\"[^>]*>([^<]*)</a>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private const string BodyColor = "#30343b";
    private const string HeadingColor = "#1f2328";
    private const string MutedColor = "#6b7280";
    private const string BorderColor = "#d9dfe3";
    private const string QuoteBackground = "#f7f7f8";
    private const string CodeBackground = "#f5f6f7";

    public static string BuildHtml(
        string markdown,
        SocialCopyProfile? profile = null,
        double fontSize = 16,
        double leading = 1.9,
        string accent = "#24766b",
        string? documentPath = null,
        Func<string, string?>? mermaidRasterizer = null,
        Func<string, string?>? mathRasterizer = null,
        Vex.Export.MarkdownExportStyle? style = null)
    {
        var resolved = profile ?? SocialCopyProfiles.Wechat;
        var body = Sanitize(ExportService.RenderBodyHtml(markdown));
        body = ReplaceMermaidBlocks(body, mermaidRasterizer);
        body = ReplaceMathSpans(body, mathRasterizer);
        body = EmbedLocalImages(body, documentPath);
        var bodyColor = style?.BodyColor ?? BodyColor;
        var mutedColor = style?.MutedColor ?? MutedColor;
        var headingColor = style?.HeadingColor ?? HeadingColor;
        body = InlineStyles(body, resolved, fontSize, leading, accent, style);
        if (resolved.Target == SocialCopyTarget.Wechat)
        {
            body = CollectExternalLinksIntoFootnotes(body, fontSize, leading, mutedColor, headingColor);
        }
        if (resolved.AppendSuffix)
        {
            body += "\n" + RenderSuffix(resolved, fontSize, leading, accent, mutedColor);
        }
        return RenderSection(body, resolved, fontSize, leading, bodyColor, style?.PageBackgroundColor);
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

    private static string RenderSection(string body, SocialCopyProfile profile, double fontSize, double leading,
        string bodyColor, string? pageBackground)
    {
        var lineHeight = FormatNumber(fontSize * (leading + 0.2)) + "px";
        var background = pageBackground is null ? string.Empty : "background:" + pageBackground + ";";
        return "<section id=\"vex-markdown\" data-target=\"" + profile.TargetName + "\"" +
               " style=\"margin:0 auto;max-width:" + profile.ContentWidth + "px;font-size:" + FormatNumber(fontSize) +
               "px;line-height:" + lineHeight + ";color:" + bodyColor + ";" + background +
               "padding:25px 30px;word-break:break-word;word-wrap:break-word;text-align:justify;letter-spacing:0;\">" +
               body + "</section>";
    }

    private static readonly Regex MermaidBlockRegex = new(
        "<pre><code class=\"language-mermaid\">([\\s\\S]*?)</code></pre>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex MathSpanRegex = new(
        "<span class=\"vex-math[^\"]*\" data-latex=\"([^\"]*)\"[^>]*>[\\s\\S]*?</span>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ImageSrcRegex = new(
        "<img\\s+src=\"([^\"]*)\"[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string ReplaceMermaidBlocks(string body, Func<string, string?>? rasterizer)
    {
        if (rasterizer is null) return body;
        return MermaidBlockRegex.Replace(body, match =>
        {
            var code = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
            var dataUri = rasterizer(code);
            return dataUri is null
                ? match.Value
                : "<img src=\"" + dataUri + "\" alt=\"diagram\" style=\"max-width:100%;display:block;margin:0 auto 16px;\">";
        });
    }

    private static string ReplaceMathSpans(string body, Func<string, string?>? rasterizer)
    {
        if (rasterizer is null) return body;
        return MathSpanRegex.Replace(body, match =>
        {
            var latex = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
            var dataUri = rasterizer(latex);
            return dataUri is null
                ? match.Value
                : "<img src=\"" + dataUri + "\" alt=\"math\" style=\"vertical-align:middle;max-width:100%;\">";
        });
    }

    private static string EmbedLocalImages(string body, string? documentPath)
    {
        if (string.IsNullOrEmpty(documentPath)) return body;
        var root = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(documentPath));
        if (root is null) return body;
        return ImageSrcRegex.Replace(body, match =>
        {
            var src = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
            if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || Uri.TryCreate(src, UriKind.Absolute, out var absolute) && absolute.Scheme.Length > 1 && absolute.Scheme != "file")
            {
                return match.Value;
            }
            var candidate = src.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
                ? TryUnescapeUri(src)
                : System.IO.Path.Combine(root, Uri.UnescapeDataString(src).Replace('/', System.IO.Path.DirectorySeparatorChar));
            if (candidate is null || !System.IO.File.Exists(candidate)) return match.Value;
            try
            {
                var bytes = System.IO.File.ReadAllBytes(candidate);
                return match.Value.Replace(src, "data:" + MimeOf(candidate) + ";base64," + Convert.ToBase64String(bytes), StringComparison.Ordinal);
            }
            catch (System.IO.IOException)
            {
                return match.Value;
            }
        });
    }

    private static string? TryUnescapeUri(string uri)
    {
        try
        {
            var local = new Uri(uri).LocalPath;
            return System.IO.Path.GetFullPath(local);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static string MimeOf(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".svg" => "image/svg+xml",
        ".bmp" => "image/bmp",
        _ => "application/octet-stream",
    };

    private static string InlineStyles(string body, SocialCopyProfile profile, double fontSize, double leading, string accent,
        Vex.Export.MarkdownExportStyle? style)
    {
        var paragraphLine = FormatNumber(fontSize * (leading + 0.2)) + "px";
        var headingColor = style?.HeadingColor ?? HeadingColor;
        var mutedColor = style?.MutedColor ?? MutedColor;
        var borderColor = style?.BorderColor ?? BorderColor;
        var quoteBackground = style?.QuoteBackgroundColor ?? QuoteBackground;
        var codeBackground = style?.CodeBackgroundColor ?? CodeBackground;
        var inlineCodeBackground = style?.InlineCodeBackgroundColor ?? "#f0f0f2";
        var inlineCodeColor = style?.InlineCodeForegroundColor is { Length: > 0 } foreground ? "color:" + foreground + ";" : string.Empty;
        var tableHeaderBackground = style?.TableHeaderBackgroundColor ?? quoteBackground;
        var preColor = style?.CodeForegroundColor is { Length: > 0 } codeForeground ? "color:" + codeForeground + ";" : string.Empty;
        var styles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["h1"] = "margin:30px 0 18px;font-size:" + FormatNumber(fontSize * 1.6) + "px;font-weight:700;line-height:1.4;text-align:center;color:" + accent + ";",
            ["h2"] = "margin:26px 0 15px;font-size:" + FormatNumber(fontSize * 1.3) + "px;font-weight:700;line-height:1.4;color:" + accent + ";border-left:4px solid " + accent + ";padding-left:10px;",
            ["h3"] = "margin:22px 0 12px;font-size:" + FormatNumber(fontSize * 1.15) + "px;font-weight:700;color:" + accent + ";",
            ["h4"] = "margin:20px 0 10px;font-size:" + FormatNumber(fontSize) + "px;font-weight:700;color:" + headingColor + ";",
            ["h5"] = "margin:18px 0 10px;font-size:" + FormatNumber(fontSize * 0.92) + "px;font-weight:600;color:" + headingColor + ";",
            ["h6"] = "margin:18px 0 10px;font-size:" + FormatNumber(fontSize * 0.86) + "px;font-weight:600;color:" + mutedColor + ";",
            ["p"] = "margin:0 0 " + paragraphLine + ";line-height:" + paragraphLine + ";letter-spacing:0;",
            ["blockquote"] = "margin:0 0 16px;padding:10px 16px;border-left:3px solid " + accent + ";background:" + quoteBackground + ";color:" + mutedColor + ";",
            ["pre"] = "white-space:pre-wrap;background:" + codeBackground + ";padding:14px 16px;border-radius:6px;overflow-wrap:anywhere;font-size:" + FormatNumber(fontSize * 0.86) + "px;line-height:1.6;" + preColor,
            ["code"] = "font-family:Consolas,monospace;background:" + inlineCodeBackground + ";padding:2px 5px;border-radius:4px;font-size:" + FormatNumber(fontSize * 0.86) + "px;" + inlineCodeColor,
            ["table"] = "width:100%;border-collapse:collapse;margin:0 0 16px;font-size:" + FormatNumber(fontSize * 0.9) + "px;",
            ["th"] = "border:1px solid " + borderColor + ";padding:8px 12px;background:" + tableHeaderBackground + ";text-align:left;font-weight:600;",
            ["td"] = "border:1px solid " + borderColor + ";padding:8px 12px;",
            ["a"] = "color:" + accent + ";text-decoration:none;font-weight:500;",
            ["img"] = "max-width:100%;height:auto;border-radius:6px;display:block;margin:0 auto 16px;",
            ["ul"] = "margin:0 0 16px;padding-left:26px;list-style-type:disc;",
            ["ol"] = "margin:0 0 16px;padding-left:26px;list-style-type:decimal;",
            ["li"] = "margin:0 0 6px;line-height:" + paragraphLine + ";",
            ["hr"] = "border:none;border-top:1px solid " + borderColor + ";margin:26px 0;",
            ["strong"] = "font-weight:700;color:" + headingColor + ";",
            ["em"] = "font-style:italic;",
            ["del"] = "text-decoration:line-through;color:" + mutedColor + ";",
            ["figure"] = "margin:0 0 16px;text-align:center;",
            ["figcaption"] = "font-size:" + FormatNumber(fontSize * 0.75) + "px;color:" + mutedColor + ";text-align:center;",
        };
        return styles.Aggregate(body, (current, entry) =>
            OpeningTag.Replace(current, match => ApplyStyle(match, entry.Key, entry.Value)));
    }

    private static string CollectExternalLinksIntoFootnotes(string body, double fontSize, double leading, string mutedColor, string headingColor)
    {
        var footnotes = new List<KeyValuePair<int, string>>();
        var numbered = ExternalAnchor.Replace(body, match =>
        {
            var url = match.Groups[1].Value;
            var text = match.Groups[2].Value;
            if (text.Length == 0)
            {
                text = url;
            }
            footnotes.Add(new KeyValuePair<int, string>(footnotes.Count + 1, url));
            return text + "<sup>[" + footnotes.Count + "]</sup>";
        });
        if (footnotes.Count == 0)
        {
            return numbered;
        }
        var items = footnotes.Select(pair =>
            "<li style=\"margin:0 0 4px;font-size:" + FormatNumber(fontSize * 0.8) + "px;color:" + mutedColor + ";\">" +
            System.Net.WebUtility.HtmlEncode(pair.Value) + "</li>");
        return numbered + "\n<p style=\"margin:20px 0 8px;font-weight:700;color:" + headingColor +
               ";\">" + Lang.T(Lang.Export.FootnoteHeading) + "</p>\n<ol style=\"margin:0;padding-left:22px;\">\n" + string.Join("\n", items) + "\n</ol>";
    }

    private static string RenderSuffix(SocialCopyProfile profile, double fontSize, double leading, string accent, string mutedColor)
    {
        var line = FormatNumber(fontSize * (leading + 0.2)) + "px";
        var anchor = "<a href=\"" + profile.SuffixLinkUrl + "\" style=\"color:" + accent + ";font-weight:700;text-decoration:none;\">" +
               System.Net.WebUtility.HtmlEncode(Lang.T(Lang.Export.BrandName)) + "</a>";
        return "<p style=\"margin:20px 0 0;line-height:" + line + ";color:" + mutedColor + ";text-align:right;\">" +
               Lang.T(Lang.Export.PublishSuffixFormat, anchor) + "</p>";
    }

    private static string FormatNumber(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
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
