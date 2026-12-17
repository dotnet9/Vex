using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Immutable;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Core.FrontMatter;
using Vex.Export;

namespace Vex.Core.Export;

public static class ExportService
{
    public static Task ExportPdfAsync(string markdown, string outputPath)
    {
        throw new NotSupportedException("PDF export route is not decided yet; the AwAUI/Arc ecosystem has no PDF writing primitive.");
    }

    public static async Task ExportPngAsync(string markdown, string outputPath)
    {
        await Task.Run(() => MarkdownDocumentExporter.ExportMarkdown(markdown, ExportKind.Png, outputPath));
    }

    public static async Task ExportDocxAsync(string markdown, string outputPath)
    {
        await Task.Run(() => MarkdownDocumentExporter.ExportMarkdown(markdown, ExportKind.Word, outputPath));
    }

    public static async Task ExportHtmlAsyncWithStandaloneCss(string markdown, string outputPath, string cssContent)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        var body = RenderBlocks(blocks);
        var document = BuildHtmlDocument(result, body, cssContent);
        await WriteAtomicallyAsync(outputPath, document);
    }

    public static async Task ExportMarkdownAsync(string markdown, string outputPath)
    {
        await WriteAtomicallyAsync(outputPath, markdown);
    }

    public static async Task ExportHtmlAsync(string markdown, string outputPath)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        var body = RenderBlocks(blocks);
        var document = BuildHtmlDocument(result, body);
        await WriteAtomicallyAsync(outputPath, document);
    }

    public static string RenderBodyHtml(string markdown)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        return RenderBlocks(blocks);
    }

    private static string RenderBlocks(ImmutableArray<MarkdownBlock> blocks)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            AppendBlock(builder, block);
        }
        return builder.ToString();
    }

    private static void AppendBlock(StringBuilder builder, MarkdownBlock block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                var level = Math.Clamp(heading.Level, 1, 6);
                builder.Append("<h").Append(level).Append('>');
                AppendInline(builder, heading.Content);
                builder.Append("</h").Append(level).Append(">\n");
                break;
            case ParagraphBlock paragraph:
                builder.Append("<p>");
                AppendInline(builder, paragraph.Content);
                builder.Append("</p>\n");
                break;
            case CodeBlock code:
                builder.Append("<pre><code");
                if (code.Language is { Length: > 0 } language)
                {
                    builder.Append(" class=\"language-").Append(Escape(language)).Append('"');
                }
                builder.Append('>');
                builder.Append(Escape(code.Code));
                builder.Append("</code></pre>\n");
                break;
            case QuoteBlock quote:
                builder.Append("<blockquote>\n");
                foreach (var inner in quote.Children)
                {
                    AppendBlock(builder, inner);
                }
                builder.Append("</blockquote>\n");
                break;
            case AlertBlock alert:
                builder.Append("<blockquote class=\"alert-").Append(Escape(alert.Kind)).Append("\">\n");
                foreach (var inner in alert.Children)
                {
                    AppendBlock(builder, inner);
                }
                builder.Append("</blockquote>\n");
                break;
            case ListBlock list:
                AppendList(builder, list);
                break;
            case TableBlock table:
                AppendTable(builder, table);
                break;
            case ThematicBreakBlock:
                builder.Append("<hr>\n");
                break;
            case HtmlBlock html:
                builder.Append(html.Html).Append('\n');
                break;
        }
    }

    private static void AppendList(StringBuilder builder, ListBlock list)
    {
        builder.Append(list.IsOrdered ? "<ol>\n" : "<ul>\n");
        foreach (var item in list.Items)
        {
            builder.Append("<li>");
            var first = true;
            foreach (var inner in item.Children)
            {
                if (inner is ParagraphBlock paragraph && first)
                {
                    AppendInline(builder, paragraph.Content);
                }
                else
                {
                    AppendBlock(builder, inner);
                }
                first = false;
            }
            builder.Append("</li>\n");
        }
        builder.Append(list.IsOrdered ? "</ol>\n" : "</ul>\n");
    }

    private static void AppendTable(StringBuilder builder, TableBlock table)
    {
        builder.Append("<table>\n<thead>\n<tr>");
        var header = table.Rows.FirstOrDefault(row => row.IsHeader);
        if (header is not null)
        {
            foreach (var cell in header.Cells)
            {
                builder.Append("<th>");
                AppendInline(builder, cell);
                builder.Append("</th>");
            }
        }
        builder.Append("</tr>\n</thead>\n<tbody>\n");
        foreach (var row in table.Rows)
        {
            builder.Append("<tr>");
            foreach (var cell in row.Cells)
            {
                builder.Append("<td>");
                AppendInline(builder, cell);
                builder.Append("</td>");
            }
            builder.Append("</tr>\n");
        }
        builder.Append("</tbody>\n</table>\n");
    }

    private static void AppendInline(StringBuilder builder, InlineContent content)
    {
        var text = content.Text;
        var spans = content.Spans.OrderBy(span => span.Start).ToList();
        var links = content.Links;
        var index = 0;
        while (index < text.Length)
        {
            var nextStart = text.Length;
            InlineSpan? active = null;
            foreach (var span in spans)
            {
                if (span.Start <= index && index < span.End)
                {
                    active = span;
                    break;
                }
                if (span.Start > index && span.Start < nextStart)
                {
                    nextStart = span.Start;
                }
            }
            if (active is not { } current)
            {
                builder.Append(Escape(text[index..Math.Min(nextStart, text.Length)]));
                index = nextStart;
                continue;
            }
            var end = Math.Min(current.End, text.Length);
            AppendStyledRun(builder, text[index..end], current, links);
            index = end;
        }
    }

    private static void AppendStyledRun(StringBuilder builder, string run, InlineSpan span, ImmutableArray<LinkTarget> links)
    {
        if (span.LinkIndex >= 0 && span.LinkIndex < links.Length)
        {
            builder.Append("<a href=\"").Append(Escape(links[span.LinkIndex].Url)).Append("\">")
                .Append(Escape(run)).Append("</a>");
            return;
        }
        if (span.Style.HasFlag(InlineStyle.Code))
        {
            builder.Append("<code>").Append(Escape(run)).Append("</code>");
            return;
        }
        var inner = Escape(run);
        if (span.Style.HasFlag(InlineStyle.Bold))
        {
            inner = "<strong>" + inner + "</strong>";
        }
        if (span.Style.HasFlag(InlineStyle.Italic))
        {
            inner = "<em>" + inner + "</em>";
        }
        if (span.Style.HasFlag(InlineStyle.Strikethrough))
        {
            inner = "<del>" + inner + "</del>";
        }
        builder.Append(inner);
    }

    private static string BuildHtmlDocument(FrontMatterResult frontMatter, string body, string? cssContent = null)
    {
        var builder = new StringBuilder();
        builder.Append("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n<meta charset=\"utf-8\">\n");
        var title = "维刻 Vex";
        foreach (var entry in frontMatter.Entries)
        {
            if (entry.Key.Equals("title", StringComparison.OrdinalIgnoreCase))
            {
                title = entry.Value;
            }
        }
        builder.Append("<title>").Append(Escape(title)).Append("</title>\n");
        if (string.IsNullOrWhiteSpace(cssContent))
        {
            builder.Append("<style>body{max-width:820px;margin:40px auto;padding:0 24px;font-family:sans-serif;line-height:1.7;color:#1f2328}pre{background:#f3f3f3;padding:12px;border-radius:8px;overflow:auto}code{font-family:monospace}table{border-collapse:collapse}td,th{border:1px solid #ddd;padding:6px 10px}blockquote{border-left:3px solid #ccc;margin:0;padding-left:14px;color:#555}</style>\n");
        }
        else
        {
            builder.Append("<style>").Append(cssContent).Append("</style>\n");
        }
        builder.Append("</head>\n<body>\n");
        if (frontMatter.HasFrontMatter && frontMatter.Entries.Count > 0)
        {
            builder.Append("<div class=\"front-matter\">\n");
            foreach (var entry in frontMatter.Entries)
            {
                builder.Append("<div><span class=\"fm-key\">").Append(Escape(entry.Key)).Append("</span> <span class=\"fm-value\">").Append(Escape(entry.Value)).Append("</span></div>\n");
            }
            builder.Append("</div>\n");
        }
        builder.Append(body);
        builder.Append("\n</body>\n</html>\n");
        return builder.ToString();
    }

    public const string DefaultCss = "body{max-width:820px;margin:40px auto;padding:0 24px;font-family:sans-serif;line-height:1.7;color:#1f2328}pre{background:#f3f3f3;padding:12px;border-radius:8px;overflow:auto}code{font-family:monospace}table{border-collapse:collapse}td,th{border:1px solid #ddd;padding:6px 10px}blockquote{border-left:3px solid #ccc;margin:0;padding-left:14px;color:#555}";

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }

    private static async Task WriteAtomicallyAsync(string path, string content)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
