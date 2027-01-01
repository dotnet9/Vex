using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Immutable;
using System.Globalization;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Core.FrontMatter;
using Vex.Export;
using Vex.FormulaMath;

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
        string? css = null, MarkdownExportStyle? style = null, MarkdownWatermarkOptions? watermark = null,
        Vex.Export.PptxExportMode pptxMode = Vex.Export.PptxExportMode.Image,
        object? markdownStyle = null, bool dark = false)
    {
        var destination = EnsureExportDestination(document, outputPath);
        if (format == "md") return WriteAtomicallyAsync(destination, document.Markdown);
        return Task.Run(async () =>
        {
        var result = FrontMatterService.Parse(document.Markdown);
        if (format == "epub")
        {
            var epubTitle = result.Entries.FirstOrDefault(entry => entry.Key.Equals("title", StringComparison.OrdinalIgnoreCase))?.Value
                ?? (document.FileName is { Length: > 0 } fileName ? Path.GetFileNameWithoutExtension(fileName) : null);
            await EpubExporter.ExportAsync(document.Markdown, destination, epubTitle,
                url => ResolveImageBytes(url, document.FilePath), language: null).ConfigureAwait(false);
            return;
        }
        if (format is "html" or "htm")
            {
                var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
                var context = BuildRenderContext(url => RebaseImage(url, document.FilePath, destination), style, CodeHighlighter);
                var body = RenderBlocks(blocks, context);
                await WriteAtomicallyAsync(destination, BuildHtmlDocument(result, body, css, watermark)).ConfigureAwait(false);
                return;
            }
            var kind = format switch
            {
                "pdf" => ExportKind.Pdf,
                "png" => ExportKind.Png,
                "docx" => ExportKind.Word,
                "pptx" => ExportKind.PowerPoint,
                _ => throw new ArgumentOutOfRangeException(nameof(format))
            };
            if (result.Entries.Count > 0 && kind != ExportKind.PowerPoint)
            {
                var header = new StringBuilder();
                foreach (var entry in result.Entries)
                    header.Append("> **").Append(EscapeMetadata(entry.Key)).Append("**  ")
                        .Append(EscapeMetadata(entry.Value)).Append("\n>\n");
                header.Append('\n').Append(result.Body);
                document = new MarkdownExportDocument(header.ToString(), document.FilePath, document.FileName);
            }
            MarkdownDocumentExporter.Export(document, kind, destination, style, watermark, pptxMode, markdownStyle, dark);
        });
    }

    public static Task ExportPrintAsync(MarkdownExportDocument document, string outputPath, string printTitle,
        string printFooter, string? css = null, MarkdownExportStyle? style = null, MarkdownWatermarkOptions? watermark = null)
    {
        var destination = EnsureExportDestination(document, outputPath);
        return Task.Run(async () =>
        {
            var result = FrontMatterService.Parse(document.Markdown);
            var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
            var context = BuildRenderContext(url => RebaseImage(url, document.FilePath, destination), style, CodeHighlighter);
            var body = RenderBlocks(blocks, context);
            await WriteAtomicallyAsync(destination,
                BuildPrintDocument(result, body, printTitle, printFooter, css, style, watermark)).ConfigureAwait(false);
        });
    }

    private static string EnsureExportDestination(MarkdownExportDocument document, string outputPath)
    {
        var destination = Path.GetFullPath(outputPath);
        if (document.FilePath is { } path && string.Equals(Path.GetFullPath(path), destination,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new IOException(Path.GetFileName(destination));
        return destination;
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

    private static byte[]? ResolveImageBytes(string url, string? source)
    {
        if (source is null || Uri.TryCreate(url, UriKind.Absolute, out var absolute) && !absolute.IsFile) return null;
        try
        {
            var baseUri = new Uri(Path.GetFullPath(source) + Path.DirectorySeparatorChar);
            var file = Uri.UnescapeDataString(new Uri(baseUri, url).LocalPath);
            return File.Exists(file) ? File.ReadAllBytes(file) : null;
        }
        catch (Exception error) when (error is UriFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
    public static string RenderBodyHtml(string markdown, Func<string, string, string>? codeHighlighter = null)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        return RenderBlocks(blocks, BuildRenderContext(null, null, codeHighlighter ?? CodeHighlighter));
    }

    public static string RenderBodyHtml(string markdown, Func<string, string>? imageUrl,
        Func<string, string, string>? codeHighlighter = null)
    {
        var result = FrontMatterService.Parse(markdown);
        var blocks = MarkdownParser.Parse(result.Body.Replace("\r\n", "\n"));
        return RenderBlocks(blocks, BuildRenderContext(imageUrl, null, codeHighlighter ?? CodeHighlighter));
    }

    public static Func<string, string, string>? CodeHighlighter { get; set; }

    public static Func<string, string?>? MermaidSvgResolver { get; set; }

    private const double DefaultBodyFontSize = 15;
    private const double MathDisplayFontSizeFactor = 1.15;
    private const string DefaultBodyColor = "#1f2328";

    private static HtmlRenderContext BuildRenderContext(Func<string, string>? imageUrl, MarkdownExportStyle? style,
        Func<string, string, string>? codeHighlighter = null) =>
        new(imageUrl, style?.BodyFontSize ?? DefaultBodyFontSize, style?.BodyColor ?? DefaultBodyColor, codeHighlighter);

    private sealed record HtmlRenderContext(Func<string, string>? ImageUrl, double MathFontSize, string MathColor,
        Func<string, string, string>? CodeHighlighter);

    private static string RenderBlocks(ImmutableArray<MarkdownBlock> blocks, HtmlRenderContext context)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            AppendBlock(builder, block, context);
        }
        return builder.ToString();
    }

    private static void AppendBlock(StringBuilder builder, MarkdownBlock block, HtmlRenderContext context)
    {
        switch (block)
        {
            case HeadingBlock heading:
                var level = Math.Clamp(heading.Level, 1, 6);
                builder.Append("<h").Append(level).Append('>');
                AppendInline(builder, heading.Content, context);
                builder.Append("</h").Append(level).Append(">\n");
                break;
            case ParagraphBlock paragraph:
                builder.Append("<p>");
                AppendInline(builder, paragraph.Content, context);
                builder.Append("</p>\n");
                break;
            case CodeBlock code:
                if (code.Language is { Length: > 0 } diagramLanguage
                    && (diagramLanguage.Trim() is "mermaid" or "mmd")
                    && MermaidSvgResolver is { } mermaidResolver)
                {
                    var diagram = mermaidResolver(code.Code);
                    if (!string.IsNullOrWhiteSpace(diagram))
                    {
                        builder.Append("<div class=\"vex-mermaid\">").Append(diagram).Append("</div>\n");
                        break;
                    }
                }
                builder.Append("<pre><code");
                if (code.Language is { Length: > 0 } language)
                {
                    builder.Append(" class=\"language-").Append(Escape(language)).Append('"');
                }
                builder.Append('>');
                var highlighted = context.CodeHighlighter is { } highlighter && code.Language is { Length: > 0 } codeLanguage
                    ? highlighter(codeLanguage, code.Code)
                    : null;
                builder.Append(highlighted ?? Escape(code.Code));
                builder.Append("</code></pre>\n");
                break;
            case QuoteBlock quote:
                builder.Append("<blockquote>\n");
                foreach (var inner in quote.Children)
                {
                    AppendBlock(builder, inner, context);
                }
                builder.Append("</blockquote>\n");
                break;
            case AlertBlock alert:
                builder.Append("<blockquote class=\"alert-").Append(Escape(alert.Kind)).Append("\">\n");
                foreach (var inner in alert.Children)
                {
                    AppendBlock(builder, inner, context);
                }
                builder.Append("</blockquote>\n");
                break;
            case ListBlock list:
                AppendList(builder, list, context);
                break;
            case TableBlock table:
                AppendTable(builder, table, context);
                break;
            case ThematicBreakBlock:
                builder.Append("<hr>\n");
                break;
            case MathBlock math:
                AppendMath(builder, math.Latex, display: true, context);
                builder.Append('\n');
                break;
            case HtmlBlock html:
                builder.Append(html.Html).Append('\n');
                break;
            case ComponentBlock { Name: "vex-toc" or "vex-frontmatter" }:
                break;
        }
    }

    private static void AppendMath(StringBuilder builder, string latex, bool display, HtmlRenderContext context)
    {
        var trimmed = latex.Trim();
        var fontSize = display ? context.MathFontSize * MathDisplayFontSizeFactor : context.MathFontSize;
        var graphic = FormulaSvg.TryRender(trimmed, display, fontSize, context.MathColor);
        if (graphic is null)
        {
            builder.Append("<span class=\"vex-math\" data-latex=\"").Append(Escape(trimmed))
                .Append("\">").Append(Escape(trimmed)).Append("</span>");
            return;
        }
        builder.Append("<span class=\"vex-math");
        if (display)
        {
            builder.Append(" vex-math-block");
        }
        builder.Append("\" data-latex=\"").Append(Escape(trimmed)).Append("\" style=\"");
        if (display)
        {
            builder.Append("display:block;text-align:center;margin:12px 0;");
        }
        else
        {
            builder.Append("display:inline-block;vertical-align:-")
                .Append(graphic.Descent.ToString("0.##", CultureInfo.InvariantCulture)).Append("px;");
        }
        builder.Append("\">").Append(graphic.Svg).Append("</span>");
    }

    private static void AppendList(StringBuilder builder, ListBlock list, HtmlRenderContext context)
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
                    AppendInline(builder, paragraph.Content, context);
                }
                else
                {
                    AppendBlock(builder, inner, context);
                }
                first = false;
            }
            builder.Append("</li>\n");
        }
        builder.Append(list.IsOrdered ? "</ol>\n" : "</ul>\n");
    }

    private static void AppendTable(StringBuilder builder, TableBlock table, HtmlRenderContext context)
    {
        builder.Append("<table>\n<thead>\n<tr>");
        var header = table.Rows.FirstOrDefault(row => row.IsHeader);
        if (header is not null)
        {
            foreach (var cell in header.Cells)
            {
                builder.Append("<th>");
                AppendInline(builder, cell, context);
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
                AppendInline(builder, cell, context);
                builder.Append("</td>");
            }
            builder.Append("</tr>\n");
        }
        builder.Append("</tbody>\n</table>\n");
    }

    private static void AppendInline(StringBuilder builder, InlineContent content, HtmlRenderContext context)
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
                    builder.Append("<img src=\"").Append(Escape(context.ImageUrl?.Invoke(url) ?? url))
                        .Append("\" alt=\"").Append(Escape(item.Alt ?? "")).Append("\">");
                }
                else if (item.Kind == InlineObjectKind.TaskCheckbox)
                    builder.Append(item.Flag ? "<input type=\"checkbox\" disabled checked>" : "<input type=\"checkbox\" disabled>");
                else if (item.Kind == InlineObjectKind.Math)
                    AppendMath(builder, item.Value ?? "", display: false, context);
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

    private static string BuildPrintDocument(FrontMatterResult frontMatter, string body, string printTitle,
        string printFooter, string? cssContent, MarkdownExportStyle? style, MarkdownWatermarkOptions? watermark)
    {
        var theme = style ?? MarkdownExportStyle.Resolve(null, null);
        var builder = new StringBuilder();
        builder.Append("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n<meta charset=\"utf-8\">\n");
        builder.Append("<title>").Append(Escape(printTitle)).Append("</title>\n");
        if (string.IsNullOrWhiteSpace(cssContent))
        {
            builder.Append("<style>").Append(DefaultCss).Append("</style>\n");
        }
        else
        {
            builder.Append("<style>").Append(cssContent).Append("</style>\n");
        }
        builder.Append("<style>").Append(BuildPrintStyles(theme)).Append("</style>\n");
        builder.Append("</head>\n<body>\n");
        builder.Append(BuildPrintToolbar());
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
        builder.Append("<article class=\"vex-print-body\">\n");
        builder.Append(body);
        builder.Append("\n</article>\n");
        builder.Append("<div class=\"vex-print-page-header\">").Append(Escape(printTitle)).Append("</div>\n");
        builder.Append("<div class=\"vex-print-page-footer\">").Append(Escape(printFooter)).Append("</div>\n");
        builder.Append(PrintScript);
        builder.Append("\n</body>\n</html>\n");
        return builder.ToString();
    }

    private static string BuildPrintToolbar()
    {
        var paper = T(Lang.Export.PrintPaper);
        var margin = T(Lang.Export.PrintMargin);
        var headerFooter = T(Lang.Export.PrintHeaderFooter);
        var normal = T(Lang.Export.PrintMarginNormal);
        var narrow = T(Lang.Export.PrintMarginNarrow);
        var wide = T(Lang.Export.PrintMarginWide);
        var print = T(Lang.Export.Print);
        var close = T(Lang.Export.PrintClose);
        return "<div class=\"vex-print-toolbar\">"
            + "<label><span>" + Escape(paper) + "</span>"
            + "<select id=\"vexPrintPaper\" onchange=\"vexApplyPrintSettings()\"><option value=\"a4\" selected>A4</option><option value=\"letter\">Letter</option></select></label>"
            + "<label><span>" + Escape(margin) + "</span>"
            + "<select id=\"vexPrintMargin\" onchange=\"vexApplyPrintSettings()\">"
            + "<option value=\"normal\" selected>" + Escape(normal) + "</option>"
            + "<option value=\"narrow\">" + Escape(narrow) + "</option>"
            + "<option value=\"wide\">" + Escape(wide) + "</option></select></label>"
            + "<label class=\"vex-print-checkbox\"><input id=\"vexPrintMetadata\" type=\"checkbox\" checked onchange=\"vexApplyPrintSettings()\">"
            + "<span>" + Escape(headerFooter) + "</span></label>"
            + "<button type=\"button\" onclick=\"vexPrint()\">" + Escape(print) + "</button>"
            + "<button type=\"button\" onclick=\"vexClose()\">" + Escape(close) + "</button>"
            + "</div>";
    }

    private static string T(string key) => Lang.T(key);

    private static string BuildPrintStyles(MarkdownExportStyle style)
    {
        return $$"""
            .vex-print-toolbar {
              position: sticky;
              top: 0;
              z-index: 20;
              box-sizing: border-box;
              display: flex;
              flex-wrap: wrap;
              justify-content: center;
              align-items: center;
              gap: 10px;
              padding: 10px 16px;
              border-bottom: 1px solid {{style.BorderColor}};
              background: {{style.PageBackgroundColor}};
              backdrop-filter: blur(8px);
            }
            .vex-print-toolbar label {
              display: flex;
              align-items: center;
              gap: 6px;
              min-height: 32px;
              color: {{style.BodyColor}};
              font-family: {{style.BodyFontFamily}};
              font-size: 13px;
              line-height: 1.2;
            }
            .vex-print-toolbar select {
              min-height: 32px;
              border: 1px solid {{style.BorderColor}};
              border-radius: 6px;
              color: {{style.BodyColor}};
              background: {{style.InlineCodeBackgroundColor}};
              font-family: {{style.BodyFontFamily}};
              font-size: 13px;
            }
            .vex-print-checkbox input {
              width: 16px;
              height: 16px;
              margin: 0;
              accent-color: {{style.LinkColor}};
            }
            .vex-print-toolbar button {
              min-width: 88px;
              min-height: 32px;
              border: 1px solid {{style.BorderColor}};
              border-radius: 6px;
              color: {{style.BodyColor}};
              background: {{style.InlineCodeBackgroundColor}};
              font-family: {{style.BodyFontFamily}};
              font-size: 13px;
              cursor: pointer;
            }
            .vex-print-toolbar button:hover { background: {{style.TableHeaderBackgroundColor}}; }
            .vex-print-page-header,
            .vex-print-page-footer {
              display: none;
            }
            @page { size: A4 portrait; margin: 16mm 18mm; }
            @media print {
              .vex-print-toolbar { display: none !important; }
              .vex-print-page-header,
              .vex-print-page-footer {
                display: block;
                position: fixed;
                left: 0;
                right: 0;
                z-index: 10;
                color: {{style.MutedColor}};
                background: {{style.PageBackgroundColor}};
                font-family: {{style.BodyFontFamily}};
                font-size: 9pt;
                line-height: 1.3;
              }
              .vex-print-page-header {
                top: 0;
                padding-bottom: 4mm;
                border-bottom: 1px solid {{style.BorderColor}};
              }
              .vex-print-page-footer {
                bottom: 0;
                padding-top: 4mm;
                border-top: 1px solid {{style.BorderColor}};
                white-space: nowrap;
                overflow: hidden;
                text-overflow: ellipsis;
              }
              body.vex-print-metadata-off .vex-print-page-header,
              body.vex-print-metadata-off .vex-print-page-footer { display: none !important; }
              html, body { background: {{style.PageBackgroundColor}}; }
              body { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
              .vex-print-body {
                max-width: none !important;
                margin: 0 !important;
                padding: 14mm 0 12mm !important;
                color: {{style.BodyColor}} !important;
                background: {{style.PageBackgroundColor}} !important;
              }
              body.vex-print-metadata-off .vex-print-body { padding: 0 !important; }
              h1, h2, h3, h4, h5, h6 { break-after: avoid; page-break-after: avoid; }
              pre, blockquote, figure, img, li { break-inside: avoid; page-break-inside: avoid; }
              table, thead, tbody, tr { page-break-inside: avoid; }
              table { page-break-inside: auto; }
              thead { display: table-header-group; }
              a { color: {{style.LinkColor}}; text-decoration: underline; }
            }
            """;
    }

    private const string PrintScript = """
        <script>
          const vexPrintPapers = {
            a4: "A4 portrait",
            letter: "Letter portrait"
          };
          const vexPrintMargins = {
            normal: "16mm 18mm",
            narrow: "10mm 12mm",
            wide: "24mm 26mm"
          };
          function vexApplyPrintSettings() {
            const paper = document.getElementById("vexPrintPaper")?.value ?? "a4";
            const margin = document.getElementById("vexPrintMargin")?.value ?? "normal";
            const metadata = document.getElementById("vexPrintMetadata")?.checked ?? true;
            let style = document.getElementById("vex-print-page-style");
            if (!style) {
              style = document.createElement("style");
              style.id = "vex-print-page-style";
              document.head.appendChild(style);
            }
            style.textContent = `@page { size: ${vexPrintPapers[paper] ?? vexPrintPapers.a4}; margin: ${vexPrintMargins[margin] ?? vexPrintMargins.normal}; }`;
            document.body.classList.toggle("vex-print-metadata-off", !metadata);
          }
          function vexPrint() { window.print(); }
          function vexClose() { window.close(); }
          window.addEventListener("load", () => {
            vexApplyPrintSettings();
            window.setTimeout(vexPrint, 250);
          });
        </script>
        """;


    public const string DefaultCss = "body{max-width:820px;margin:40px auto;padding:0 24px;font-family:sans-serif;line-height:1.7;color:#1f2328}pre{background:#f3f3f3;padding:12px;border-radius:8px;overflow:auto}code{font-family:monospace}table{border-collapse:collapse}td,th{border:1px solid #ddd;padding:6px 10px}blockquote{border-left:3px solid #ccc;margin:0;padding-left:14px;color:#555}.vex-mermaid{margin:16px 0;text-align:center}.vex-mermaid svg{max-width:100%;height:auto}";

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
            if (!OperatingSystem.IsWindows() && File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            {
                throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
            }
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
