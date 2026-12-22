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
    public static Task ExportPdfAsync(string markdown, string outputPath) =>
        ExportAsync(new MarkdownExportDocument(markdown), "pdf", outputPath);

    public static Task ExportPngAsync(string markdown, string outputPath) =>
        ExportAsync(new MarkdownExportDocument(markdown), "png", outputPath);

    public static Task ExportDocxAsync(string markdown, string outputPath) =>
        ExportAsync(new MarkdownExportDocument(markdown), "docx", outputPath);

    public static Task ExportHtmlAsyncWithStandaloneCss(string markdown, string outputPath, string cssContent) =>
        ExportAsync(new MarkdownExportDocument(markdown), "html", outputPath, cssContent);

    public static Task ExportMarkdownAsync(string markdown, string outputPath) =>
        ExportAsync(new MarkdownExportDocument(markdown), "md", outputPath);

    public static Task ExportHtmlAsync(string markdown, string outputPath) =>
        ExportAsync(new MarkdownExportDocument(markdown), "html", outputPath);

    public static Task ExportAsync(MarkdownExportDocument document, string format, string outputPath,
        string? css = null, MarkdownExportStyle? style = null, MarkdownWatermarkOptions? watermark = null)
    {
        var destination = Path.GetFullPath(outputPath);
        if (document.FilePath is { } path && string.Equals(Path.GetFullPath(path), destination,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new IOException(Path.GetFileName(destination));

        if (format == "md") return WriteAtomicallyAsync(destination, document.Markdown);
        return Task.Run(async () =>
        {
            var result = FrontMatterService.Parse(document.Markdown);
            if (format is "html" or "htm")
            {
                var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
                var body = RenderBlocks(blocks, url => RebaseImage(url, document.FilePath, destination));
                await WriteAtomicallyAsync(destination, BuildHtmlDocument(result, body, css, watermark)).ConfigureAwait(false);
                return;
            }
            var kind = format switch
            {
                "pdf" => ExportKind.Pdf,
                "png" => ExportKind.Png,
                "docx" => ExportKind.Word,
                _ => throw new ArgumentOutOfRangeException(nameof(format))
            };
            if (result.Entries.Count > 0)
            {
                var header = new StringBuilder();
                foreach (var entry in result.Entries)
                    header.Append("> **").Append(EscapeMetadata(entry.Key)).Append("**  ")
                        .Append(EscapeMetadata(entry.Value)).Append("\n>\n");
                header.Append('\n').Append(result.Body);
                document = new MarkdownExportDocument(header.ToString(), document.FilePath, document.FileName);
            }
            MarkdownDocumentExporter.Export(document, kind, destination, style, watermark);
        });
    }

    private static string EscapeMetadata(string value)
    {
        var result = new StringBuilder();
        foreach (var ch in value)
        {
            if (char.IsAscii(ch) && (char.IsPunctuation(ch) || char.IsSymbol(ch))) result.Append('\\');
            result.Append(ch);
        }
        return result.ToString();
    }

    private static string RebaseImage(string url, string? source, string destination)
    {
        if (source is null || !Uri.TryCreate(url, UriKind.Relative, out var relative)) return url;
        var sourceUri = new Uri(Path.GetFullPath(source)).AbsoluteUri;
        var image = new Uri(new Uri(sourceUri), relative);
        var rebased = new Uri(destination).MakeRelativeUri(image);
        return rebased.IsAbsoluteUri ? url : rebased.OriginalString;
    }
    public static string RenderBodyHtml(string markdown)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        return RenderBlocks(blocks);
    }

    private static string RenderBlocks(ImmutableArray<MarkdownBlock> blocks, Func<string, string>? imageUrl = null)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            AppendBlock(builder, block, imageUrl);
        }
        return builder.ToString();
    }

    private static void AppendBlock(StringBuilder builder, MarkdownBlock block, Func<string, string>? imageUrl)
    {
        switch (block)
        {
            case HeadingBlock heading:
                var level = Math.Clamp(heading.Level, 1, 6);
                builder.Append("<h").Append(level).Append('>');
                AppendInline(builder, heading.Content, imageUrl);
                builder.Append("</h").Append(level).Append(">\n");
                break;
            case ParagraphBlock paragraph:
                builder.Append("<p>");
                AppendInline(builder, paragraph.Content, imageUrl);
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
                    AppendBlock(builder, inner, imageUrl);
                }
                builder.Append("</blockquote>\n");
                break;
            case AlertBlock alert:
                builder.Append("<blockquote class=\"alert-").Append(Escape(alert.Kind)).Append("\">\n");
                foreach (var inner in alert.Children)
                {
                    AppendBlock(builder, inner, imageUrl);
                }
                builder.Append("</blockquote>\n");
                break;
            case ListBlock list:
                AppendList(builder, list, imageUrl);
                break;
            case TableBlock table:
                AppendTable(builder, table, imageUrl);
                break;
            case ThematicBreakBlock:
                builder.Append("<hr>\n");
                break;
            case MathBlock math:
                builder.Append("<span class=\"vex-math\" data-latex=\"").Append(Escape(math.Latex))
                    .Append("\">").Append(Escape(math.Latex)).Append("</span>").Append('\n');
                break;
            case HtmlBlock html:
                builder.Append(html.Html).Append('\n');
                break;
            case FrontMatterBlock:
            case TocBlock:
                break;
        }
    }

    private static void AppendList(StringBuilder builder, ListBlock list, Func<string, string>? imageUrl)
    {
        builder.Append(list.IsOrdered ? "<ol>\n" : "<ul>\n");
        foreach (var item in list.Items)
        {
            builder.Append("<li>");
            if (item.Task is { } completed)
                builder.Append(completed ? "<input type=\"checkbox\" disabled checked> " : "<input type=\"checkbox\" disabled> ");
            var first = true;
            foreach (var inner in item.Children)
            {
                if (inner is ParagraphBlock paragraph && first)
                {
                    AppendInline(builder, paragraph.Content, imageUrl);
                }
                else
                {
                    AppendBlock(builder, inner, imageUrl);
                }
                first = false;
            }
            builder.Append("</li>\n");
        }
        builder.Append(list.IsOrdered ? "</ol>\n" : "</ul>\n");
    }

    private static void AppendTable(StringBuilder builder, TableBlock table, Func<string, string>? imageUrl)
    {
        builder.Append("<table>\n<thead>\n<tr>");
        var header = table.Rows.FirstOrDefault(row => row.IsHeader);
        if (header is not null)
        {
            foreach (var cell in header.Cells)
            {
                builder.Append("<th>");
                AppendInline(builder, cell, imageUrl);
                builder.Append("</th>");
            }
        }
        builder.Append("</tr>\n</thead>\n<tbody>\n");
        foreach (var row in table.Rows)
        {
            if (row.IsHeader) continue;
            builder.Append("<tr>");
            foreach (var cell in row.Cells)
            {
                builder.Append("<td>");
                AppendInline(builder, cell, imageUrl);
                builder.Append("</td>");
            }
            builder.Append("</tr>\n");
        }
        builder.Append("</tbody>\n</table>\n");
    }

    private static void AppendInline(StringBuilder builder, InlineContent content, Func<string, string>? imageUrl)
    {
        var text = content.Text;
        var spans = content.Spans.OrderBy(span => span.Start).ToList();
        var links = content.Links;
        var objects = content.Objects.OrderBy(item => item.Offset).ToArray();
        var nextObject = 0;
        var index = 0;
        while (index < text.Length)
        {
            while (nextObject < objects.Length && objects[nextObject].Offset < index) nextObject++;
            var boundary = nextObject < objects.Length ? Math.Min(text.Length, objects[nextObject].Offset) : text.Length;
            if (index == boundary)
            {
                var item = objects[nextObject++];
                if (item.Kind == InlineObjectKind.Image)
                {
                    var url = item.Value ?? "";
                    builder.Append("<img src=\"").Append(Escape(imageUrl?.Invoke(url) ?? url))
                        .Append("\" alt=\"").Append(Escape(item.Alt ?? "")).Append("\">");
                }
                else if (item.Kind == InlineObjectKind.TaskCheckbox)
                    builder.Append(item.Flag ? "<input type=\"checkbox\" disabled checked>" : "<input type=\"checkbox\" disabled>");
                else if (item.Kind == InlineObjectKind.Math)
                    builder.Append("<span class=\"vex-math\" data-latex=\"").Append(Escape(item.Value ?? ""))
                        .Append("\">").Append(Escape(item.Value ?? "")).Append("</span>");
                else builder.Append(Escape(item.Value ?? item.Alt ?? ""));
                index++;
                continue;
            }
            var nextStart = boundary;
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
            var end = Math.Min(current.End, boundary);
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

    private static string BuildHtmlDocument(FrontMatterResult frontMatter, string body, string? cssContent = null, MarkdownWatermarkOptions? watermark = null)
    {
        var builder = new StringBuilder();
        builder.Append("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n<meta charset=\"utf-8\">\n");
        var title = Lang.T(Lang.Export.BrandName);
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
        AppendWatermark(builder, watermark);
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

    private const int WatermarkTileCount = 64;

    private const string WatermarkCss = ".vex-watermark{position:fixed;inset:0;overflow:hidden;pointer-events:none;display:flex;flex-wrap:wrap;align-content:flex-start;z-index:9}" +
        ".vex-watermark>div{height:180px;width:280px;display:flex;justify-content:center;align-items:center}" +
        ".vex-watermark>div>span{transform:rotate(-24deg);max-width:270px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}";

    private static void AppendWatermark(StringBuilder builder, MarkdownWatermarkOptions? watermark)
    {
        if (watermark is not { Enabled: true }) return;
        var style = watermark.TextStyle();
        var text = Escape(watermark.Text!);
        builder.Append("<style>").Append(WatermarkCss).Append("</style>\n");
        builder.Append("<div class=\"vex-watermark\" aria-hidden=\"true\">");
        for (var i = 0; i < WatermarkTileCount; i++)
        {
            builder.Append("<div><span style=\"").Append(style).Append("\">").Append(text).Append("</span></div>");
        }
        builder.Append("</div>\n");
    }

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
        Directory.CreateDirectory(directory);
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
