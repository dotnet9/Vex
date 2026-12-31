using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Xml.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.FormulaMath;

namespace Vex.Export;

public static class MarkdownDocxExporter
{
    private const string StylesRelationshipId = "rIdStyles";
    private const string WatermarkHeaderRelationshipId = "rIdWatermarkHeader";
    private const long EmuPerPixelAt96Dpi = 9525;
    private const long MaxImageWidthEmu = 9026L * 635L;
    private const int MaxImageBytes = 32 * 1024 * 1024;
    private const double MathRasterScale = 2.0;
    private const double MathDisplayFontSizeFactor = 1.15;

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace Xml = "http://www.w3.org/XML/1998/namespace";
    private static readonly XNamespace Wp = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace Pic = "http://schemas.openxmlformats.org/drawingml/2006/picture";

    public static void Export(MarkdownExportDocument document, string path, MarkdownExportStyle? style = null, MarkdownWatermarkOptions? watermark = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        style ??= MarkdownExportStyle.Resolve(null, null);
        var destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            WritePackage(document, temporary, style, watermark);
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void WritePackage(MarkdownExportDocument document, string path, MarkdownExportStyle style, MarkdownWatermarkOptions? watermark = null)
    {
        var context = new DocxExportContext(document.FilePath);
        var documentXml = BuildDocument(document, style, context, watermark is { Enabled: true });

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        WriteEntry(archive, "[Content_Types].xml", BuildContentTypes(watermark is { Enabled: true }));
        WriteEntry(archive, "_rels/.rels", BuildPackageRelationships());
        WriteEntry(archive, "word/_rels/document.xml.rels", BuildDocumentRelationships(context.ImageParts, watermark is { Enabled: true }));
        if (watermark is { Enabled: true })
        {
            WriteEntry(archive, "word/header1.xml", BuildWatermarkHeader(watermark));
        }
        WriteEntry(archive, "word/document.xml", documentXml);
        WriteEntry(archive, "word/styles.xml", BuildStyles(style));
        foreach (var image in context.ImageParts)
        {
            WriteEntry(archive, $"word/{image.Target}", image.Bytes);
        }
    }

    private static XDocument BuildContentTypes(bool withHeader = false)
    {
        var types = new XDocument(
            new XElement(ContentTypes + "Types",
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "xml"),
                    new XAttribute("ContentType", "application/xml")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "png"),
                    new XAttribute("ContentType", "image/png")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "jpg"),
                    new XAttribute("ContentType", "image/jpeg")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "jpeg"),
                    new XAttribute("ContentType", "image/jpeg")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "gif"),
                    new XAttribute("ContentType", "image/gif")),
                new XElement(ContentTypes + "Default",
                    new XAttribute("Extension", "bmp"),
                    new XAttribute("ContentType", "image/bmp")),
                new XElement(ContentTypes + "Override",
                    new XAttribute("PartName", "/word/document.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml")),
                new XElement(ContentTypes + "Override",
                    new XAttribute("PartName", "/word/styles.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"))));
        if (withHeader)
        {
            types.Root!.Add(new XElement(ContentTypes + "Override",
                new XAttribute("PartName", "/word/header1.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml")));
        }
        return types;
    }

    private static XDocument BuildPackageRelationships()
    {
        return new XDocument(
            new XElement(Rel + "Relationships",
                new XElement(Rel + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "word/document.xml"))));
    }

    private static XDocument BuildDocumentRelationships(IReadOnlyList<DocxImagePart> images, bool withHeader = false)
    {
        var relationships = new XElement(Rel + "Relationships",
            new XElement(Rel + "Relationship",
                new XAttribute("Id", StylesRelationshipId),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                new XAttribute("Target", "styles.xml")));

        foreach (var image in images)
        {
            relationships.Add(new XElement(Rel + "Relationship",
                new XAttribute("Id", image.RelationshipId),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image"),
                new XAttribute("Target", image.Target)));
        }

        if (withHeader)
        {
            relationships.Add(new XElement(Rel + "Relationship",
                new XAttribute("Id", WatermarkHeaderRelationshipId),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/header"),
                new XAttribute("Target", "header1.xml")));
        }

        return new XDocument(relationships);
    }

    private static XDocument BuildDocument(MarkdownExportDocument document, MarkdownExportStyle style, DocxExportContext context, bool withHeader = false)
    {
        var parsed = MarkdownParser.Parse(document.Markdown);
        var body = new XElement(W + "body");
        foreach (var block in parsed)
        {
            AddBlock(body, block, style, context, 0);
        }

        if (!body.Elements().Any())
        {
            body.Add(CreateParagraph(string.Empty));
        }

        body.Add(CreateSectionProperties(withHeader));
        return new XDocument(
            new XElement(W + "document",
                new XAttribute(XNamespace.Xmlns + "w", W.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "r", R.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "wp", Wp.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "a", A.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "pic", Pic.NamespaceName),
                body));
    }

    private static XDocument BuildStyles(MarkdownExportStyle style)
    {
        return new XDocument(
            new XElement(W + "styles",
                new XAttribute(XNamespace.Xmlns + "w", W.NamespaceName),
                new XElement(W + "docDefaults",
                    new XElement(W + "rPrDefault",
                        CreateStyleRunProperties(style, style.BodyFontFamily, style.BodyFontSize, style.BodyColor)),
                    new XElement(W + "pPrDefault",
                        new XElement(W + "pPr", CreateParagraphSpacing(style)))),
                CreateNormalStyle(style),
                CreateHeadingStyle("Heading1", "heading 1", style.Heading1FontSize, style.HeadingColor, style, 1),
                CreateHeadingStyle("Heading2", "heading 2", style.Heading2FontSize, style.HeadingColor, style, 2),
                CreateHeadingStyle("Heading3", "heading 3", style.Heading3FontSize, style.BodyColor, style, 3),
                CreateHeadingStyle("Heading4", "heading 4", style.Heading4FontSize, style.BodyColor, style, 4),
                CreateHeadingStyle("Heading5", "heading 5", style.Heading5FontSize, style.BodyColor, style, 5),
                CreateHeadingStyle("Heading6", "heading 6", style.Heading6FontSize, style.BodyColor, style, 6)));
    }

    private static XElement CreateNormalStyle(MarkdownExportStyle style)
    {
        return new XElement(W + "style",
            new XAttribute(W + "type", "paragraph"),
            new XAttribute(W + "default", "1"),
            new XAttribute(W + "styleId", "Normal"),
            new XElement(W + "name", new XAttribute(W + "val", "Normal")),
            new XElement(W + "qFormat"),
            new XElement(W + "pPr", CreateParagraphSpacing(style)),
            CreateStyleRunProperties(style, style.BodyFontFamily, style.BodyFontSize, style.BodyColor));
    }

    private static XElement CreateHeadingStyle(
        string styleId,
        string name,
        double fontSize,
        string color,
        MarkdownExportStyle style,
        int level)
    {
        var paragraphProperties = new XElement(W + "pPr",
            new XElement(W + "spacing",
                new XAttribute(W + "before", "360"),
                new XAttribute(W + "after", "200")));
        if (level == 2)
        {
            paragraphProperties.Add(new XElement(W + "pBdr",
                new XElement(W + "bottom",
                    new XAttribute(W + "val", "single"),
                    new XAttribute(W + "sz", "8"),
                    new XAttribute(W + "space", "4"),
                    new XAttribute(W + "color", CssColorToWordColor(style.HeadingColor)))));
        }

        return new XElement(W + "style",
            new XAttribute(W + "type", "paragraph"),
            new XAttribute(W + "styleId", styleId),
            new XElement(W + "name", new XAttribute(W + "val", name)),
            new XElement(W + "basedOn", new XAttribute(W + "val", "Normal")),
            new XElement(W + "next", new XAttribute(W + "val", "Normal")),
            new XElement(W + "uiPriority", new XAttribute(W + "val", "9")),
            new XElement(W + "qFormat"),
            paragraphProperties,
            CreateStyleRunProperties(style, style.BodyFontFamily, fontSize, color, bold: true));
    }

    private static XElement CreateStyleRunProperties(
        MarkdownExportStyle style,
        string fontFamily,
        double fontSize,
        string color,
        bool bold = false)
    {
        var runProperties = new XElement(W + "rPr",
            CreateRunFonts(fontFamily),
            new XElement(W + "color", new XAttribute(W + "val", CssColorToWordColor(color))),
            new XElement(W + "sz", new XAttribute(W + "val", ToHalfPoints(fontSize))),
            new XElement(W + "szCs", new XAttribute(W + "val", ToHalfPoints(fontSize))));

        if (bold)
        {
            runProperties.AddFirst(new XElement(W + "b"));
        }

        return runProperties;
    }

    private static XElement CreateParagraphSpacing(MarkdownExportStyle style)
    {
        return new XElement(W + "spacing",
            new XAttribute(W + "after", "160"),
            new XAttribute(W + "line", ToLineSpacing(style.LineHeightRatio)),
            new XAttribute(W + "lineRule", "auto"));
    }

    private static void AddBlock(
        XElement body,
        MarkdownBlock block,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        switch (block)
        {
            case HeadingBlock heading:
                body.Add(CreateHeading(heading, style, context));
                break;
            case ParagraphBlock paragraph:
                body.Add(CreateParagraph(paragraph.Content, style, context, depth));
                break;
            case ListBlock list:
                AddList(body, list, style, context, depth);
                break;
            case QuoteBlock quote:
                AddQuote(body, quote.Children, style, context, depth);
                break;
            case AlertBlock alert:
                AddQuote(body, alert.Children, style, context, depth);
                break;
            case CodeBlock code:
                if (IsDiagramFence(code) && context.TryCreateDiagramRun(code.Code, out var diagramRun))
                {
                    body.Add(new XElement(W + "p", diagramRun));
                    break;
                }
                AddCodeBlock(body, code, style);
                break;
            case MathBlock math:
                AddMathBlock(body, math, style, context);
                break;
            case ThematicBreakBlock:
                body.Add(CreateHorizontalRule(style));
                break;
            case TableBlock table:
                body.Add(CreateTable(table, style, context));
                break;
            case DefinitionListBlock definitionList:
                AddDefinitionList(body, definitionList, style, context, depth);
                break;
            case CustomContainerBlock container:
                foreach (var child in container.Children)
                {
                    AddBlock(body, child, style, context, depth);
                }

                break;
            case HtmlBoxBlock htmlBox:
                foreach (var child in htmlBox.Children)
                {
                    AddBlock(body, child, style, context, depth);
                }

                break;
            case HtmlBlock html:
                body.Add(CreateParagraph(html.Html));
                break;
            case ComponentBlock { Name: "vex-toc" or "vex-frontmatter" }:
                break;
        }
    }

    private static XElement CreateHeading(HeadingBlock heading, MarkdownExportStyle style, DocxExportContext context)
    {
        var paragraph = CreateParagraph(heading.Content, style, context, 0);
        paragraph.AddFirst(
            new XElement(W + "pPr",
                new XElement(W + "pStyle",
                    new XAttribute(W + "val", $"Heading{Math.Clamp(heading.Level, 1, 6)}"))));
        foreach (var run in paragraph.Elements(W + "r"))
        {
            AddRunProperty(run, new XElement(W + "b"));
        }

        return paragraph;
    }

    private static XElement CreateParagraph(
        InlineContent? content,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        var paragraph = new XElement(W + "p");
        if (depth > 0)
        {
            paragraph.Add(new XElement(W + "pPr",
                new XElement(W + "ind", new XAttribute(W + "left", Math.Min(depth, 4) * 360))));
        }

        foreach (var run in CreateRuns(content, style, context))
        {
            paragraph.Add(run);
        }

        if (!paragraph.Elements(W + "r").Any())
        {
            paragraph.Add(CreateTextRun(string.Empty));
        }

        return paragraph;
    }

    private static XElement CreateParagraph(string text)
    {
        return new XElement(W + "p", CreateTextRun(text));
    }

    private static void AddQuote(
        XElement body,
        IReadOnlyList<MarkdownBlock> children,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        foreach (var child in children)
        {
            switch (child)
            {
                case ParagraphBlock paragraph:
                    body.Add(CreateQuoteParagraph(paragraph.Content, style, context, depth));
                    break;
                case QuoteBlock nested:
                    AddQuote(body, nested.Children, style, context, depth + 1);
                    break;
                case AlertBlock nested:
                    AddQuote(body, nested.Children, style, context, depth + 1);
                    break;
                default:
                    AddBlock(body, child, style, context, depth + 1);
                    break;
            }
        }
    }

    private static XElement CreateQuoteParagraph(
        InlineContent? content,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        var paragraph = CreateParagraph(content, style, context, depth + 1);
        var paragraphProperties = paragraph.Element(W + "pPr");
        if (paragraphProperties is null)
        {
            paragraphProperties = new XElement(W + "pPr");
            paragraph.AddFirst(paragraphProperties);
        }

        paragraphProperties.Add(
            new XElement(W + "pBdr",
                new XElement(W + "left",
                    new XAttribute(W + "val", "single"),
                    new XAttribute(W + "sz", "16"),
                    new XAttribute(W + "space", "6"),
                    new XAttribute(W + "color", CssColorToWordColor(style.QuoteBorderColor)))),
            new XElement(W + "shd",
                new XAttribute(W + "val", "clear"),
                new XAttribute(W + "fill", CssColorToWordColor(style.QuoteBackgroundColor))));

        return paragraph;
    }

    private static void AddList(
        XElement body,
        ListBlock list,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        var index = list.StartNumber > 0 ? list.StartNumber : 1;

        foreach (var item in list.Items)
        {
            var marker = item.Task is { } task
                ? task ? "[x]" : "[ ]"
                : list.IsOrdered ? $"{index}." : "•";
            if (list.IsOrdered)
            {
                index++;
            }

            var markerRun = CreateTextRun($"{marker} ");
            AddRunProperty(markerRun,
                new XElement(W + "b"),
                new XElement(W + "color", new XAttribute(W + "val", CssColorToWordColor(style.HeadingColor))));

            var paragraph = new XElement(W + "p",
                new XElement(W + "pPr",
                    new XElement(W + "ind", new XAttribute(W + "left", Math.Min(depth + 1, 5) * 360))),
                markerRun);
            var firstParagraph = item.Children.OfType<ParagraphBlock>().FirstOrDefault();
            if (firstParagraph is not null)
            {
                foreach (var run in CreateRuns(firstParagraph.Content, style, context))
                {
                    paragraph.Add(run);
                }
            }

            body.Add(paragraph);
            foreach (var child in item.Children.Where(child => !ReferenceEquals(child, firstParagraph)))
            {
                AddBlock(body, child, style, context, depth + 1);
            }
        }
    }

    private static void AddDefinitionList(
        XElement body,
        DefinitionListBlock definitionList,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        foreach (var item in definitionList.Items)
        {
            foreach (var term in item.Terms)
            {
                var termParagraph = CreateParagraph(term, style, context, depth);
                foreach (var run in termParagraph.Elements(W + "r"))
                {
                    AddRunProperty(run, new XElement(W + "b"));
                }

                body.Add(termParagraph);
            }

            foreach (var definition in item.Definitions)
            {
                body.Add(CreateParagraphParagraphBlock(definition, style, context, depth + 1));
            }
        }
    }

    private static XElement CreateParagraphParagraphBlock(
        MarkdownBlock block,
        MarkdownExportStyle style,
        DocxExportContext context,
        int depth)
    {
        return block switch
        {
            ParagraphBlock paragraph => CreateParagraph(paragraph.Content, style, context, depth),
            _ => CreateParagraph(string.Empty),
        };
    }

    private static void AddMathBlock(XElement body, MathBlock math, MarkdownExportStyle style, DocxExportContext context)
    {
        var paragraph = new XElement(W + "p");
        if (context.TryCreateMathRun(math.Latex, display: true, style, out var run))
        {
            paragraph.Add(new XElement(W + "pPr",
                new XElement(W + "spacing",
                    new XAttribute(W + "before", "160"),
                    new XAttribute(W + "after", "160")),
                new XElement(W + "jc",
                    new XAttribute(W + "val", "center"))));
            paragraph.Add(run);
        }
        else
        {
            paragraph.Add(CreateTextRun(math.Latex));
        }

        body.Add(paragraph);
    }

    private static bool IsDiagramFence(CodeBlock code) =>
        MarkdownDocumentExporter.MermaidImageProvider is not null
        && code.Language is { Length: > 0 } language
        && language.Trim() is "mermaid" or "mmd";

    private static void AddCodeBlock(XElement body, CodeBlock code, MarkdownExportStyle style)
    {
        var lines = code.Code.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            body.Add(CreateCodeParagraph(line: lines[i], style, isFirst: i == 0, isLast: i == lines.Length - 1));
        }
    }

    private static XElement CreateCodeParagraph(string line, MarkdownExportStyle style, bool isFirst, bool isLast)
    {
        var paragraph = CreateParagraph(line);
        paragraph.AddFirst(CreateCodeParagraphProperties(style, isFirst, isLast));
        foreach (var run in paragraph.Elements(W + "r"))
        {
            AddRunProperty(run,
                CreateRunFonts(style.MonoFontFamily),
                new XElement(W + "color", new XAttribute(W + "val", CssColorToWordColor(style.CodeForegroundColor))));
        }

        return paragraph;
    }

    private static XElement CreateCodeParagraphProperties(MarkdownExportStyle style, bool isFirst, bool isLast)
    {
        var borders = new XElement(W + "pBdr");
        if (isFirst)
        {
            borders.Add(CreateBorder("top", style.BorderColor));
        }

        borders.Add(CreateBorder("left", style.BorderColor));
        if (isLast)
        {
            borders.Add(CreateBorder("bottom", style.BorderColor));
        }

        borders.Add(CreateBorder("right", style.BorderColor));

        return new XElement(W + "pPr",
            new XElement(W + "spacing",
                new XAttribute(W + "before", isFirst ? "80" : "0"),
                new XAttribute(W + "after", isLast ? "160" : "0"),
                new XAttribute(W + "line", ToLineSpacing(style.LineHeightRatio)),
                new XAttribute(W + "lineRule", "auto")),
            new XElement(W + "ind",
                new XAttribute(W + "left", "160"),
                new XAttribute(W + "right", "160")),
            borders,
            new XElement(W + "shd",
                new XAttribute(W + "val", "clear"),
                new XAttribute(W + "fill", CssColorToWordColor(style.CodeBackgroundColor))));
    }

    private static XElement CreateHorizontalRule(MarkdownExportStyle style)
    {
        return new XElement(W + "p",
            new XElement(W + "pPr",
                new XElement(W + "pBdr",
                    new XElement(W + "bottom",
                        new XAttribute(W + "val", "single"),
                        new XAttribute(W + "sz", "6"),
                        new XAttribute(W + "space", "1"),
                        new XAttribute(W + "color", CssColorToWordColor(style.BorderColor))))));
    }

    private static XElement CreateTable(TableBlock table, MarkdownExportStyle style, DocxExportContext context)
    {
        var element = new XElement(W + "tbl",
            new XElement(W + "tblPr",
                new XElement(W + "tblBorders",
                    CreateBorder("top", style.BorderColor),
                    CreateBorder("left", style.BorderColor),
                    CreateBorder("bottom", style.BorderColor),
                    CreateBorder("right", style.BorderColor),
                    CreateBorder("insideH", style.BorderColor),
                    CreateBorder("insideV", style.BorderColor))));

        foreach (var row in table.Rows)
        {
            var rowElement = new XElement(W + "tr");
            foreach (var cell in row.Cells)
            {
                var cellElement = new XElement(W + "tc");
                if (row.IsHeader)
                {
                    cellElement.Add(new XElement(W + "tcPr",
                        new XElement(W + "shd",
                            new XAttribute(W + "fill", CssColorToWordColor(style.TableHeaderBackgroundColor)))));
                }

                cellElement.Add(CreateParagraph(cell, style, context, 0));
                rowElement.Add(cellElement);
            }

            element.Add(rowElement);
        }

        return element;
    }

    private static XElement CreateBorder(string name, string color)
    {
        return new XElement(W + name,
            new XAttribute(W + "val", "single"),
            new XAttribute(W + "sz", "4"),
            new XAttribute(W + "space", "0"),
            new XAttribute(W + "color", CssColorToWordColor(color)));
    }

    private static IEnumerable<XElement> CreateRuns(InlineContent? content, MarkdownExportStyle style, DocxExportContext context)
    {
        if (content is null || content.Text.Length == 0)
        {
            yield break;
        }

        var spans = content.Spans.OrderBy(span => span.Start).ToList();
        var objects = content.Objects.OrderBy(item => item.Offset).ToList();
        var cursor = 0;

        foreach (var span in spans)
        {
            var start = Math.Clamp(span.Start, 0, content.Text.Length);
            var end = Math.Clamp(span.End, start, content.Text.Length);
            if (start > cursor)
            {
                yield return CreateTextRun(content.Text[cursor..start]);
            }

            var text = content.Text[start..end];
            if (span.LinkIndex >= 0 && span.LinkIndex < content.Links.Length)
            {
                var link = content.Links[span.LinkIndex];
                var linkRun = CreateStyledRun(text, span, content, style);
                AddRunProperty(linkRun,
                    new XElement(W + "color", new XAttribute(W + "val", CssColorToWordColor(style.LinkColor))),
                    new XElement(W + "u", new XAttribute(W + "val", "single")));
                yield return linkRun;
                if (!string.IsNullOrWhiteSpace(link.Url))
                {
                    yield return CreateTextRun($" ({WebUtility.HtmlDecode(link.Url)})");
                }
            }
            else if (text.Length > 0)
            {
                yield return CreateStyledRun(text, span, content, style);
            }

            cursor = Math.Max(cursor, end);
        }

        foreach (var item in objects)
        {
            var offset = Math.Clamp(item.Offset, 0, content.Text.Length);
            if (offset < cursor)
            {
                continue;
            }

            if (offset > cursor)
            {
                yield return CreateTextRun(content.Text[cursor..offset]);
            }

            switch (item.Kind)
            {
                case InlineObjectKind.Image:
                    if (context.TryCreateImageRun(item, out var imageRun))
                    {
                        yield return imageRun;
                    }
                    else
                    {
                        yield return CreateTextRun(string.IsNullOrWhiteSpace(item.Alt) ? item.Value ?? string.Empty : item.Alt);
                    }

                    break;
                case InlineObjectKind.TaskCheckbox:
                    yield return CreateTextRun(item.Flag ? "[x] " : "[ ] ");
                    break;
                case InlineObjectKind.Math:
                    if (context.TryCreateMathRun(item.Value ?? string.Empty, display: false, style, out var mathRun))
                    {
                        yield return mathRun;
                    }
                    else
                    {
                        yield return CreateTextRun(item.Value ?? string.Empty);
                    }

                    break;
                default:
                    break;
            }

            cursor = offset + 1;
        }

        if (cursor < content.Text.Length)
        {
            yield return CreateTextRun(content.Text[cursor..]);
        }
    }

    private static XElement CreateStyledRun(string text, InlineSpan span, InlineContent content, MarkdownExportStyle style)
    {
        var run = CreateTextRun(text);
        if ((span.Style & InlineStyle.Bold) != 0)
        {
            AddRunProperty(run, new XElement(W + "b"));
        }

        if ((span.Style & InlineStyle.Italic) != 0)
        {
            AddRunProperty(run, new XElement(W + "i"));
        }

        if ((span.Style & InlineStyle.Strikethrough) != 0)
        {
            AddRunProperty(run, new XElement(W + "strike"));
        }

        if ((span.Style & InlineStyle.Underline) != 0)
        {
            AddRunProperty(run, new XElement(W + "u", new XAttribute(W + "val", "single")));
        }

        if ((span.Style & InlineStyle.Code) != 0 || (span.Style & InlineStyle.Keyboard) != 0)
        {
            AddRunProperty(run,
                CreateRunFonts(style.MonoFontFamily),
                new XElement(W + "color", new XAttribute(W + "val", CssColorToWordColor(style.CodeForegroundColor))),
                new XElement(W + "shd",
                    new XAttribute(W + "val", "clear"),
                    new XAttribute(W + "fill", CssColorToWordColor(style.InlineCodeBackgroundColor))));
        }

        if (span.TextStyleIndex >= 0 && span.TextStyleIndex < content.TextStyles.Length)
        {
            ApplyHtmlTextStyle(run, content.TextStyles[span.TextStyleIndex], style);
        }

        return run;
    }

    private static void ApplyHtmlTextStyle(XElement run, HtmlTextStyle textStyle, MarkdownExportStyle style)
    {
        if (textStyle.IsDefault)
        {
            return;
        }

        var properties = run.Element(W + "rPr");
        if (properties is null)
        {
            properties = new XElement(W + "rPr");
            run.AddFirst(properties);
        }

        if (EnsureReadable(textStyle.Foreground, textStyle.Background, style.BodyColor) is { } foreground)
        {
            properties.Element(W + "color")?.Remove();
            properties.Add(new XElement(W + "color", new XAttribute(W + "val", $"{foreground.R:X2}{foreground.G:X2}{foreground.B:X2}")));
        }

        if (textStyle.Background is { } background)
        {
            properties.Element(W + "shd")?.Remove();
            properties.Add(new XElement(W + "shd",
                new XAttribute(W + "val", "clear"),
                new XAttribute(W + "fill", $"{background.R:X2}{background.G:X2}{background.B:X2}")));
        }

        if (textStyle.FontSize is { } fontSize)
        {
            var halfPoints = ToHalfPoints(fontSize);
            properties.Element(W + "sz")?.Remove();
            properties.Element(W + "szCs")?.Remove();
            properties.Add(new XElement(W + "sz", new XAttribute(W + "val", halfPoints)));
            properties.Add(new XElement(W + "szCs", new XAttribute(W + "val", halfPoints)));
        }

        if (textStyle.Bold is { } bold)
        {
            properties.Element(W + "b")?.Remove();
            if (bold)
            {
                properties.AddFirst(new XElement(W + "b"));
            }
        }

        if (textStyle.Italic is { } italic)
        {
            properties.Element(W + "i")?.Remove();
            if (italic)
            {
                properties.Add(new XElement(W + "i"));
            }
        }
    }

    private static CssColor? EnsureReadable(CssColor? authored, CssColor? background, string fallbackColor)
    {
        if (authored is not { } color)
        {
            return null;
        }

        var surface = background ?? InferSurface(color);
        return ContrastRatio(color, surface) < 2.2 ? ParseWordColor(fallbackColor) : color;
    }

    private static CssColor InferSurface(CssColor foreground)
    {
        return RelativeLuminance(foreground) > 0.5
            ? new CssColor(255, 0x1E, 0x1E, 0x1E)
            : new CssColor(255, 0xFF, 0xFF, 0xFF);
    }

    private static double ContrastRatio(CssColor a, CssColor b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        var lighter = Math.Max(la, lb);
        var darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(CssColor color)
    {
        static double Channel(byte value)
        {
            var normalized = value / 255.0;
            return normalized <= 0.03928 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    private static CssColor ParseWordColor(string color)
    {
        var hex = CssColorToWordColor(color);
        return new CssColor(
            255,
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex.Substring(2, 2), 16),
            Convert.ToByte(hex.Substring(4, 2), 16));
    }

    private static XElement CreateTextRun(string text)
    {
        return new XElement(W + "r",
            new XElement(W + "t",
                new XAttribute(Xml + "space", "preserve"),
                text));
    }

    private static XElement CreateImageRun(
        string relationshipId,
        string fileName,
        string description,
        int imageId,
        long widthEmu,
        long heightEmu)
    {
        return new XElement(W + "r",
            new XElement(W + "drawing",
                new XElement(Wp + "inline",
                    new XAttribute("distT", "0"),
                    new XAttribute("distB", "0"),
                    new XAttribute("distL", "0"),
                    new XAttribute("distR", "0"),
                    new XElement(Wp + "extent",
                        new XAttribute("cx", widthEmu),
                        new XAttribute("cy", heightEmu)),
                    new XElement(Wp + "effectExtent",
                        new XAttribute("l", "0"),
                        new XAttribute("t", "0"),
                        new XAttribute("r", "0"),
                        new XAttribute("b", "0")),
                    new XElement(Wp + "docPr",
                        new XAttribute("id", imageId),
                        new XAttribute("name", $"Picture {imageId}"),
                        new XAttribute("descr", description)),
                    new XElement(Wp + "cNvGraphicFramePr",
                        new XElement(A + "graphicFrameLocks",
                            new XAttribute("noChangeAspect", "1"))),
                    new XElement(A + "graphic",
                        new XElement(A + "graphicData",
                            new XAttribute("uri", Pic.NamespaceName),
                            new XElement(Pic + "pic",
                                new XElement(Pic + "nvPicPr",
                                    new XElement(Pic + "cNvPr",
                                        new XAttribute("id", imageId),
                                        new XAttribute("name", fileName),
                                        new XAttribute("descr", description)),
                                    new XElement(Pic + "cNvPicPr")),
                                new XElement(Pic + "blipFill",
                                    new XElement(A + "blip",
                                        new XAttribute(R + "embed", relationshipId)),
                                    new XElement(A + "stretch",
                                        new XElement(A + "fillRect"))),
                                new XElement(Pic + "spPr",
                                    new XElement(A + "xfrm",
                                        new XElement(A + "off",
                                            new XAttribute("x", "0"),
                                            new XAttribute("y", "0")),
                                        new XElement(A + "ext",
                                            new XAttribute("cx", widthEmu),
                                            new XAttribute("cy", heightEmu))),
                                    new XElement(A + "prstGeom",
                                        new XAttribute("prst", "rect"),
                                        new XElement(A + "avLst")))))))));
    }

    private static void AddRunProperty(XElement run, params XElement[] properties)
    {
        var runProperties = run.Element(W + "rPr");
        if (runProperties is null)
        {
            runProperties = new XElement(W + "rPr");
            run.AddFirst(runProperties);
        }

        foreach (var property in properties)
        {
            runProperties.Add(property);
        }
    }

    private static XElement CreateRunFonts(string fontFamily)
    {
        var primary = ResolvePrimaryFontFamily(fontFamily);
        var eastAsia = ResolveEastAsiaFontFamily(fontFamily);
        return new XElement(W + "rFonts",
            new XAttribute(W + "ascii", primary),
            new XAttribute(W + "hAnsi", primary),
            new XAttribute(W + "eastAsia", eastAsia),
            new XAttribute(W + "cs", primary));
    }

    private static XElement CreateSectionProperties(bool withHeader = false)
    {
        var section = new XElement(W + "sectPr",
            new XElement(W + "pgSz",
                new XAttribute(W + "w", "11906"),
                new XAttribute(W + "h", "16838")),
            new XElement(W + "pgMar",
                new XAttribute(W + "top", "1440"),
                new XAttribute(W + "right", "1440"),
                new XAttribute(W + "bottom", "1440"),
                new XAttribute(W + "left", "1440"),
                new XAttribute(W + "header", "720"),
                new XAttribute(W + "footer", "720"),
                new XAttribute(W + "gutter", "0")));
        if (withHeader)
        {
            section.AddFirst(new XElement(W + "headerReference",
                new XAttribute(W + "type", "default"),
                new XAttribute(R + "id", WatermarkHeaderRelationshipId)));
        }
        return section;
    }

    private static bool TryGetImageContentType(string path, out string extension, out string contentType)
    {
        extension = Path.GetExtension(path).ToLowerInvariant();
        contentType = extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".webp" => "image/webp",
            _ => string.Empty
        };

        return contentType.Length > 0;
    }

    private static (long Width, long Height) CalculateImageSizeEmu(int pixelWidth, int pixelHeight)
    {
        var width = Math.Max(1L, pixelWidth * EmuPerPixelAt96Dpi);
        var height = Math.Max(1L, pixelHeight * EmuPerPixelAt96Dpi);
        if (width <= MaxImageWidthEmu)
        {
            return (width, height);
        }

        var ratio = (double)MaxImageWidthEmu / width;
        return (MaxImageWidthEmu, Math.Max(1L, (long)Math.Round(height * ratio)));
    }

    private static string CssColorToWordColor(string color)
    {
        return color.TrimStart('#').Length >= 6
            ? color.TrimStart('#')[..6]
            : "000000";
    }

    private static string ToHalfPoints(double points)
    {
        return Math.Max(1, (int)Math.Round(points * 2d)).ToString(CultureInfo.InvariantCulture);
    }

    private static string ToLineSpacing(double lineHeightRatio)
    {
        return Math.Max(240, (int)Math.Round(240d * lineHeightRatio)).ToString(CultureInfo.InvariantCulture);
    }

    private static string ResolvePrimaryFontFamily(string fontFamily)
    {
        return EnumerateFontFamilies(fontFamily).FirstOrDefault() ?? "Arial";
    }

    private static string ResolveEastAsiaFontFamily(string fontFamily)
    {
        var families = EnumerateFontFamilies(fontFamily).ToArray();
        foreach (var preferred in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "SimSun" })
        {
            if (families.Any(family => family.Equals(preferred, StringComparison.OrdinalIgnoreCase)))
            {
                return preferred;
            }
        }

        return families.FirstOrDefault() ?? "Microsoft YaHei UI";
    }

    private static IEnumerable<string> EnumerateFontFamilies(string fontFamily)
    {
        foreach (var family in fontFamily.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = family.Trim('\'', '"');
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                yield return normalized;
            }
        }
    }

    private static void WriteEntry(ZipArchive archive, string path, XDocument document)
    {
        var entry = archive.CreateEntry(path);
        using var stream = entry.Open();
        document.Save(stream);
    }

    private static void WriteEntry(ZipArchive archive, string path, byte[] bytes)
    {
        var entry = archive.CreateEntry(path);
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static bool TryLoadImageBytes(string? source, string? documentPath, out byte[] bytes)
    {
        bytes = [];
        try
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return false;
            }

            var normalized = source.Trim();
            if (normalized.StartsWith("data:image", StringComparison.OrdinalIgnoreCase))
            {
                var commaIndex = normalized.IndexOf(',');
                if (commaIndex < 0)
                {
                    return false;
                }

                var metadata = normalized[..commaIndex];
                if (!metadata.Contains(";base64", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                bytes = Convert.FromBase64String(normalized[(commaIndex + 1)..]);
                return bytes.Length is > 0 and <= MaxImageBytes;
            }

            if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                if (uri.Scheme is "http" or "https")
                {
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                    using var response = client.Send(new HttpRequestMessage(HttpMethod.Get, uri));
                    response.EnsureSuccessStatusCode();
                    using var stream = response.Content.ReadAsStream();
                    bytes = ReadBytes(stream, MaxImageBytes);
                    return bytes.Length > 0;
                }

                if (uri.IsFile)
                {
                    return TryReadLocalFile(uri.LocalPath, out bytes);
                }
            }

            return TryReadLocalFile(ResolveLocalImagePath(normalized, documentPath), out bytes);
        }
        catch (Exception ex) when (ex is IOException
                                   or UnauthorizedAccessException
                                   or ArgumentException
                                   or NotSupportedException
                                   or PathTooLongException
                                   or InvalidDataException
                                   or HttpRequestException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownDocxExporter] {ex}", ex);
            bytes = [];
            return false;
        }
    }

    private static bool TryReadLocalFile(string path, out byte[] bytes)
    {
        bytes = [];
        if (!File.Exists(path))
        {
            return false;
        }

        var fileInfo = new FileInfo(path);
        if (fileInfo.Length is <= 0 or > MaxImageBytes)
        {
            return false;
        }

        bytes = File.ReadAllBytes(path);
        return bytes.Length is > 0 and <= MaxImageBytes;
    }

    private static string ResolveLocalImagePath(string source, string? documentPath)
    {
        var normalized = source.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalized))
        {
            return normalized;
        }

        var baseDirectory = string.IsNullOrWhiteSpace(documentPath)
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(Path.GetFullPath(documentPath));
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = AppContext.BaseDirectory;
        }

        try
        {
            return Path.GetFullPath(Path.Combine(baseDirectory, Uri.UnescapeDataString(normalized)));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Path.GetFullPath(Path.Combine(baseDirectory, normalized));
        }
    }

    private static byte[] ReadBytes(Stream source, long maxBytes)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (memory.Length + read > maxBytes)
            {
                throw new InvalidDataException("Markdown image data is too large.");
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    private sealed class DocxExportContext(string? documentPath)
    {
        private int _imageIndex;
        private readonly Dictionary<string, MathImagePart> _mathParts = new(StringComparer.Ordinal);

        public List<DocxImagePart> ImageParts { get; } = [];

        public bool TryCreateMathRun(string latex, bool display, MarkdownExportStyle style, out XElement run)
        {
            run = null!;
            if (string.IsNullOrWhiteSpace(latex)) return false;
            var trimmed = latex.Trim();
            var key = (display ? "block|" : "inline|") + trimmed;
            if (!_mathParts.TryGetValue(key, out var part))
            {
                var fontSize = display ? style.BodyFontSize * MathDisplayFontSizeFactor : style.BodyFontSize;
                var bitmap = FormulaImage.TryRenderPng(trimmed, display, fontSize, style.BodyColor, style.PageBackgroundColor, MathRasterScale);
                if (bitmap is null) return false;
                var imageId = ++_imageIndex;
                part = new MathImagePart($"rIdImage{imageId}", $"media/image{imageId}.png", bitmap.PixelWidth, bitmap.PixelHeight);
                _mathParts[key] = part;
                ImageParts.Add(new DocxImagePart(part.RelationshipId, part.Target, bitmap.Png));
            }

            var logicalWidth = Math.Max(1, (int)Math.Round(part.PixelWidth / MathRasterScale));
            var logicalHeight = Math.Max(1, (int)Math.Round(part.PixelHeight / MathRasterScale));
            var (widthEmu, heightEmu) = CalculateImageSizeEmu(logicalWidth, logicalHeight);
            run = CreateImageRun(part.RelationshipId, Path.GetFileName(part.Target), trimmed, ++_imageIndex, widthEmu, heightEmu);
            return true;
        }

        public bool TryCreateDiagramRun(string code, out XElement run)
        {
            run = null!;
            if (string.IsNullOrWhiteSpace(code)) return false;
            var trimmed = code.Trim();
            var key = "diagram|" + trimmed;
            if (!_mathParts.TryGetValue(key, out var part))
            {
                var image = MarkdownDocumentExporter.MermaidImageProvider?.Invoke(trimmed);
                if (image is null) return false;
                var imageId = ++_imageIndex;
                part = new MathImagePart($"rIdImage{imageId}", $"media/image{imageId}.png", image.Width, image.Height);
                _mathParts[key] = part;
                ImageParts.Add(new DocxImagePart(part.RelationshipId, part.Target, image.Bytes));
            }

            var (widthEmu, heightEmu) = CalculateImageSizeEmu(part.PixelWidth, part.PixelHeight);
            run = CreateImageRun(part.RelationshipId, Path.GetFileName(part.Target), trimmed, ++_imageIndex, widthEmu, heightEmu);
            return true;
        }

        public bool TryCreateImageRun(InlineObject image, out XElement run)
        {
            run = null!;
            if (!TryLoadImageBytes(image.Value, documentPath, out var bytes))
            {
                return false;
            }

            var extension = ResolveImageExtension(image.Value, bytes);
            var normalized = NormalizeImageBytes(bytes, ref extension);
            if (normalized is null)
            {
                return false;
            }

            var bitmap = AwAUI.Imaging.ImageDecoder.Decode(normalized);
            if (bitmap is null)
            {
                return false;
            }

            int pixelWidth;
            int pixelHeight;
            try
            {
                pixelWidth = bitmap.Width;
                pixelHeight = bitmap.Height;
            }
            finally
            {
                bitmap.Dispose();
            }

            if (pixelWidth <= 0 || pixelHeight <= 0 || !TryGetImageContentType($"image{extension}", out _, out _))
            {
                return false;
            }

            var imageId = ++_imageIndex;
            var relationshipId = $"rIdImage{imageId}";
            var fileName = $"image{imageId}{extension}";
            var target = $"media/{fileName}";
            var description = string.IsNullOrWhiteSpace(image.Alt) ? image.Value ?? fileName : image.Alt;
            var (widthEmu, heightEmu) = CalculateImageSizeEmu(pixelWidth, pixelHeight);
            ImageParts.Add(new DocxImagePart(relationshipId, target, normalized));
            run = CreateImageRun(relationshipId, fileName, description, imageId, widthEmu, heightEmu);
            return true;
        }

        private static string ResolveImageExtension(string? source, byte[] bytes)
        {
            var extension = Path.GetExtension(source ?? string.Empty).ToLowerInvariant();
            if (extension is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp")
            {
                return extension;
            }

            return DetectExtension(bytes);
        }

        private static string DetectExtension(byte[] bytes)
        {
            if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            {
                return ".png";
            }

            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            {
                return ".jpg";
            }

            if (bytes.Length >= 6 && bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8')
            {
                return ".gif";
            }

            if (bytes.Length >= 2 && bytes[0] == 0x42 && bytes[1] == 0x4D)
            {
                return ".bmp";
            }

            return ".png";
        }

        private static byte[]? NormalizeImageBytes(byte[] bytes, ref string extension)
        {
            try
            {
                if (extension is ".png" or ".jpg" or ".jpeg" or ".bmp")
                {
                    return bytes;
                }

                var bitmap = AwAUI.Imaging.ImageDecoder.Decode(bytes);
                if (bitmap is null)
                {
                    return null;
                }

                try
                {
                    var encoded = AwAUI.Imaging.PngCodec.Encode(bitmap);
                    extension = ".png";
                    return encoded;
                }
                finally
                {
                    bitmap.Dispose();
                }
            }
            catch (Exception ex) when (ex is IOException
                                       or UnauthorizedAccessException
                                       or ArgumentException
                                       or NotSupportedException
                                       or InvalidDataException
                                       or InvalidOperationException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownDocxExporter] {ex}", ex);
                return null;
            }
        }
    }

    private sealed record DocxImagePart(string RelationshipId, string Target, byte[] Bytes);

    private sealed record MathImagePart(string RelationshipId, string Target, int PixelWidth, int PixelHeight);

    private static XDocument BuildWatermarkHeader(MarkdownWatermarkOptions watermark)
    {
        var color = string.IsNullOrWhiteSpace(watermark.Color) ? "#24766B" : watermark.Color;
        var opacity = Math.Clamp(watermark.Opacity, 0, 50) / 100d;
        var scale = Math.Clamp(watermark.Size, 12, 36) / 21d;
        var width = FormattableString.Invariant($"{427.85 * scale:F2}pt");
        var height = FormattableString.Invariant($"{106.95 * scale:F2}pt");
        var v = XNamespace.Get("urn:schemas-microsoft-com:vml");
        var o = XNamespace.Get("urn:schemas-microsoft-com:office:office");
        var w10 = XNamespace.Get("urn:schemas-microsoft-com:office:word");
        return new XDocument(
            new XElement(W + "hdr",
                new XAttribute(XNamespace.Xmlns + "v", v),
                new XAttribute(XNamespace.Xmlns + "o", o),
                new XAttribute(XNamespace.Xmlns + "w10", w10),
                new XElement(W + "p",
                    new XElement(W + "pPr",
                        new XElement(W + "pStyle", new XAttribute(W + "val", "Header"))),
                    new XElement(W + "r",
                        new XElement(W + "rPr", new XElement(W + "noProof")),
                        new XElement(W + "pict",
                            new XElement(v + "shapetype",
                                new XAttribute("id", "_x0000_t136"),
                                new XAttribute(XNamespace.Xmlns + "o", o + "spt"),
                                new XAttribute(W + "coordsize", "21600,21600"),
                                new XAttribute(W + "path", "m@7,l@8,m@5,21600l@6,21600e"),
                                new XElement(v + "stroke",
                                    new XAttribute("joinstyle", "miter")),
                                new XElement(v + "formulas")),
                            new XElement(v + "shape",
                                new XAttribute("id", "PowerPlusWaterMarkObject"),
                                new XAttribute(o + "spid", "_x0000_s2049"),
                                new XAttribute("type", "#_x0000_t136"),
                                new XAttribute("style", FormattableString.Invariant(
                                    $"position:absolute;margin-left:0;margin-top:0;width:{width};height:{height};rotation:315;z-index:-251656192;mso-position-horizontal:center;mso-position-horizontal-relative:margin;mso-position-vertical:center;mso-position-vertical-relative:margin")),
                                new XAttribute(o + "allowincell", "f"),
                                new XAttribute("fillcolor", color),
                                new XAttribute("stroked", "f"),
                                new XElement(v + "fill",
                                    new XAttribute("opacity", FormattableString.Invariant($"{opacity:F2}"))),
                                new XElement(v + "textpath",
                                    new XAttribute("style", FormattableString.Invariant(
                                        $"font-family:&quot;Microsoft YaHei&quot;;font-size:{Math.Clamp(watermark.Size, 12, 36) * 2:F0}pt")),
                                    new XAttribute("string", watermark.Text ?? string.Empty))))))));
    }
}
