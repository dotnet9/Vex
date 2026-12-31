using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using AwA.Arc;
using StreamMark.Core.Highlighting;

namespace Vex.Services;

public static class CodeHighlightHtmlExporter
{
    public static string? Highlight(string language, string code)
    {
        if (!ArcHighlighting.IsEnabled)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[CodeHighlightHtmlExporter] highlighting disabled, fallback plain: {language}");
            return null;
        }
        if (!MarkdownCodeHighlighter.Shared.SupportsLanguage(language))
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[CodeHighlightHtmlExporter] language unsupported, fallback plain: {language}");
            return null;
        }
        try
        {
            using var session = MarkdownCodeHighlighter.Shared.CreateSession(language, HighlightThemeKind.Light);
            var normalized = code.Replace("\r\n", "\n").TrimEnd('\n');
            var rows = session.Update(normalized);
            var lines = normalized.Split('\n');
            var builder = new StringBuilder();
            for (var index = 0; index < lines.Length; index++)
            {
                if (index > 0) builder.Append('\n');
                var text = lines[index];
                var tokens = index < rows.Count ? rows[index].ToList() : [];
                var cursor = 0;
                foreach (var token in tokens)
                {
                    if (token.Length <= 0 || token.Start < cursor) continue;
                    var start = Math.Min(token.Start, text.Length);
                    var end = Math.Min(token.Start + token.Length, text.Length);
                    if (end <= start) continue;
                    builder.Append(WebUtility.HtmlEncode(text[cursor..start]));
                    var color = token.Foreground & 0xFFFFFF;
                    builder.Append("<span style=\"color:#").Append(color.ToString("X6")).Append(";\">")
                        .Append(WebUtility.HtmlEncode(text[start..end])).Append("</span>");
                    cursor = end;
                }
                builder.Append(WebUtility.HtmlEncode(text[cursor..]));
            }
            return builder.ToString();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[CodeHighlightHtmlExporter] {language}: {error.Message}", error);
            return null;
        }
    }
}
