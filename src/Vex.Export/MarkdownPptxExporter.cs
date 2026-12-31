using System.Globalization;
using System.IO.Compression;
using System.Text;
using AwAUI.Graphics;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.UI;
using AwAUI.Themes.Fluent;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.FormulaMath;

namespace Vex.Export;

public static class MarkdownPptxExporter
{
    private const int SlideWidthEmu = 12192000;
    private const int SlideHeightEmu = 6858000;
    private const int MarginEmu = 838200;
    private const int TitleTopEmu = 406400;
    private const int TitleHeightEmu = 1200000;
    private const int BodyTopEmu = TitleTopEmu + TitleHeightEmu + 152400;
    private const int BodyBottomEmu = 406400;
    private const float SlideWidthLogical = 1280f;
    private const float SlideHeightLogical = 720f;
    private const double SlideRenderScale = 2.0;
    private const int EmuPerPx = 9525;

    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private const string PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string RelSlide = R + "/slide";
    private const string RelSlideMaster = R + "/slideMaster";
    private const string RelSlideLayout = R + "/slideLayout";
    private const string RelTheme = R + "/theme";
    private const string RelImage = R + "/image";

    public static void Export(
        MarkdownExportDocument document,
        string path,
        MarkdownExportStyle? exportStyle = null,
        PptxExportMode mode = PptxExportMode.Image,
        MarkdownWatermarkOptions? watermark = null,
        object? markdownStyle = null,
        bool dark = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var style = exportStyle ?? MarkdownExportStyle.Resolve(null, null);
        var styleOverride = MarkdownPngRenderer.AsMarkdownStyle(markdownStyle);
        var fallbackTitle = Path.GetFileNameWithoutExtension(document.FileName);
        var slides = MarkdownSlideSlicer.Create(document.Markdown, fallbackTitle);
        var media = new List<byte[]>();
        var built = new List<PptxSlide>();
        foreach (var slide in slides)
        {
            var builtSlide = mode == PptxExportMode.Image
                ? BuildImageSlide(slide, document, style, watermark, media, styleOverride, dark)
                : BuildTextSlide(slide, document, style, media);
            built.Add(builtSlide);
        }
        WritePackage(path, built, media);
    }

    private static PptxSlide BuildImageSlide(
        MarkdownSlide slide,
        MarkdownExportDocument document,
        MarkdownExportStyle style,
        MarkdownWatermarkOptions? watermark,
        List<byte[]> media,
        StreamMark.AwAUI.Rendering.MarkdownStyle? markdownStyle,
        bool dark)
    {
        var options = new MarkdownPngExportOptions
        {
            Width = (int)SlideWidthLogical,
            Height = (int)SlideHeightLogical,
            Scale = SlideRenderScale,
            DarkTheme = dark,
            TrimToContent = false,
            Title = slide.Title
        };
        using var content = MarkdownPngRenderer.RenderFrame(
            new MarkdownExportDocument(slide.Content, document.FilePath),
            style, options, (int)SlideWidthLogical, (int)SlideHeightLogical, SlideRenderScale, watermark: watermark,
            markdownStyle: markdownStyle);
        media.Add(EncodeCanvas(content, style));
        var name = $"image{media.Count}.png";
        var shapes = Picture(2, "rId2", 0, 0, SlideWidthEmu, SlideHeightEmu);
        return new PptxSlide(SlideXml(style.PageBackgroundColor, shapes), [("rId2", name)]);
    }

    private static PptxSlide BuildTextSlide(
        MarkdownSlide slide,
        MarkdownExportDocument document,
        MarkdownExportStyle style,
        List<byte[]> media)
    {
        var blocks = MarkdownParser.Parse(slide.Content).ToList();
        var prose = new StringBuilder();
        var pictures = new List<PptxPicture>();
        var start = blocks.Count > 0 && blocks[0] is HeadingBlock ? 1 : 0;
        for (var i = start; i < blocks.Count; i++)
        {
            AppendBlock(prose, pictures, blocks[i], style, document, media, muted: false, level: 0);
        }
        var bodyWidth = SlideWidthEmu - MarginEmu * 2;
        var bodyHeight = SlideHeightEmu - BodyBottomEmu - BodyTopEmu;
        var shapes = new StringBuilder();
        var shapeId = 2;
        shapes.Append(TextBox(shapeId++, MarginEmu, TitleTopEmu, bodyWidth, TitleHeightEmu,
            ProseBody(Paragraph(Escape(slide.Title), 3000, style.HeadingColor, bold: true, style), autofit: false)));
        var pictureRids = new List<(string Rid, string Name)>();
        if (pictures.Count == 0)
        {
            if (prose.Length > 0)
            {
                shapes.Append(TextBox(shapeId++, MarginEmu, BodyTopEmu, bodyWidth, bodyHeight, ProseBody(prose.ToString(), autofit: true)));
            }
        }
        else
        {
            var proseHeight = prose.Length == 0 ? 0 : (int)(bodyHeight * 0.45);
            if (proseHeight > 0)
            {
                shapes.Append(TextBox(shapeId++, MarginEmu, BodyTopEmu, bodyWidth, proseHeight, ProseBody(prose.ToString(), autofit: true)));
            }
            var pictureTop = BodyTopEmu + proseHeight + (proseHeight > 0 ? 152400 : 0);
            var sliceHeight = (SlideHeightEmu - BodyBottomEmu - pictureTop) / pictures.Count;
            for (var i = 0; i < pictures.Count; i++)
            {
                var picture = pictures[i];
                media.Add(picture.Png);
                var rid = $"rId{pictureRids.Count + 2}";
                pictureRids.Add((rid, $"image{media.Count}.png"));
                var slotHeight = Math.Max(1, sliceHeight - 76200);
                var fit = FitRect(picture.WidthPx * EmuPerPx, picture.HeightPx * EmuPerPx, bodyWidth, slotHeight);
                var x = MarginEmu + (bodyWidth - fit.Width) / 2;
                var y = pictureTop + i * sliceHeight + (sliceHeight - fit.Height) / 2;
                shapes.Append(Picture(shapeId++, rid, x, y, fit.Width, fit.Height));
            }
        }
        return new PptxSlide(SlideXml(style.PageBackgroundColor, shapes.ToString()), pictureRids);
    }

    private static void AppendBlock(
        StringBuilder prose,
        List<PptxPicture> pictures,
        MarkdownBlock block,
        MarkdownExportStyle style,
        MarkdownExportDocument document,
        List<byte[]> media,
        bool muted,
        int level)
    {
        switch (block)
        {
            case HeadingBlock heading:
                ParagraphXml(prose, heading.Content, HeadingSize(heading.Level), style, muted, bold: true, level: level);
                return;
            case ParagraphBlock paragraph:
                ParagraphXml(prose, paragraph.Content, 1600, style, muted, bold: false, level: level);
                return;
            case ListBlock list:
                AppendList(prose, list, style, document, media, pictures, muted, level);
                return;
            case QuoteBlock quote:
                foreach (var child in quote.Children)
                {
                    AppendBlock(prose, pictures, child, style, document, media, muted: true, level);
                }
                return;
            case AlertBlock alert:
                ParagraphRaw(prose, alert.Kind.ToUpperInvariant(), 1400, style.HeadingColor, bold: true, level);
                foreach (var child in alert.Children)
                {
                    AppendBlock(prose, pictures, child, style, document, media, muted: true, level);
                }
                return;
            case CodeBlock code:
                AppendCode(prose, code, style, level);
                return;
            case MathBlock math:
                AppendMath(pictures, math, style, media);
                return;
            case TableBlock table:
                AppendTable(pictures, table, style, document, media);
                return;
            case DefinitionListBlock definitions:
                foreach (var entry in definitions.Items)
                {
                    foreach (var term in entry.Terms)
                    {
                        ParagraphXml(prose, term, 1600, style, muted: true, bold: true, level: level);
                    }
                    foreach (var definition in entry.Definitions)
                    {
                        AppendBlock(prose, pictures, definition, style, document, media, muted: true, level: level + 1);
                    }
                }
                return;
            case CustomContainerBlock container:
                foreach (var child in container.Children)
                {
                    AppendBlock(prose, pictures, child, style, document, media, muted, level);
                }
                return;
            case HtmlBoxBlock htmlBox:
                foreach (var child in htmlBox.Children)
                {
                    AppendBlock(prose, pictures, child, style, document, media, muted, level);
                }
                return;
            default:
                return;
        }
    }

    private static int HeadingSize(int level) => level switch
    {
        <= 1 => 3000,
        2 => 2200,
        3 => 1800,
        _ => 1600
    };

    private static void AppendList(
        StringBuilder prose,
        ListBlock list,
        MarkdownExportStyle style,
        MarkdownExportDocument document,
        List<byte[]> media,
        List<PptxPicture> pictures,
        bool muted,
        int level)
    {
        foreach (var item in list.Items)
        {
            foreach (var child in item.Children)
            {
                switch (child)
                {
                    case ParagraphBlock paragraph:
                        ParagraphXml(prose, paragraph.Content, 1500, style, muted, bold: false, level: level, bullet: true, ordered: list.IsOrdered);
                        break;
                    case ListBlock nested:
                        AppendList(prose, nested, style, document, media, pictures, muted, level + 1);
                        break;
                    default:
                        AppendBlock(prose, pictures, child, style, document, media, muted, level + 1);
                        break;
                }
            }
        }
    }

    private static void ParagraphXml(StringBuilder prose, InlineContent? content, int size, MarkdownExportStyle style,
        bool muted, bool bold, int level, bool bullet = false, bool ordered = false)
    {
        var body = content is null ? string.Empty : BuildRuns(content, size, style, muted, bold);
        if (body.Length == 0) return;
        prose.Append("<a:p><a:pPr").Append(ParagraphProperties(level, bullet, ordered)).Append("</a:pPr>").Append(body).Append("</a:p>");
    }

    private static void ParagraphRaw(StringBuilder prose, string rawText, int size, string color, bool bold, int level)
    {
        prose.Append("<a:p><a:pPr").Append(ParagraphProperties(level, bullet: false, ordered: false)).Append("</a:pPr>")
            .Append(RunXml(Escape(rawText), size, color, bold, null, null)).Append("</a:p>");
    }

    private static string ParagraphProperties(int level, bool bullet, bool ordered)
    {
        var indent = bullet
            ? ordered
                ? " marL=\"228600\" indent=\"-228600\"><a:buFont typeface=\"Arial\"/><a:buAutoNum type=\"arabicPeriod\"/>"
                : $" marL=\"{228600 * (level + 1)}\" indent=\"-228600\"><a:buFont typeface=\"Arial\"/><a:buChar char=\"•\"/>"
            : level > 0
                ? $" marL=\"{228600 * (level + 1)}\" indent=\"0\"><a:buNone/>"
                : " marL=\"0\" indent=\"0\"><a:buNone/>";
        return indent.Insert(indent.IndexOf('>') + 1, "<a:lnSpc><a:spcPct val=\"118000\"/></a:lnSpc><a:spcBef><a:spcPts val=\"600\"/></a:spcBef>");
    }

    private static string BuildRuns(InlineContent content, int size, MarkdownExportStyle style, bool muted, bool paragraphBold)
    {
        var pieces = new StringBuilder();
        var bodyFont = FirstFamily(style.BodyFontFamily);
        var monoFont = FirstFamily(style.MonoFontFamily);
        var spans = content.Spans.OrderBy(span => span.Start).ToList();
        var objects = content.Objects.OrderBy(item => item.Offset).ToList();
        var cursor = 0;
        foreach (var span in spans)
        {
            var start = Math.Clamp(span.Start, 0, content.Text.Length);
            var end = Math.Clamp(span.End, start, content.Text.Length);
            if (start > cursor) pieces.Append(RunXml(Escape(content.Text[cursor..start]), size, style.BodyColor, paragraphBold, bodyFont, null));
            var text = content.Text[start..end];
            var isLink = span.LinkIndex >= 0 && span.LinkIndex < content.Links.Length;
            var color = isLink ? style.LinkColor : muted ? style.MutedColor : style.BodyColor;
            pieces.Append(StyledRun(text, span, size, style, color, bodyFont, monoFont, paragraphBold));
            cursor = Math.Max(cursor, end);
        }
        foreach (var item in objects)
        {
            var offset = Math.Clamp(item.Offset, 0, content.Text.Length);
            if (offset < cursor) continue;
            if (offset > cursor) pieces.Append(RunXml(Escape(content.Text[cursor..offset]), size, style.BodyColor, paragraphBold, bodyFont, null));
            switch (item.Kind)
            {
                case InlineObjectKind.TaskCheckbox:
                    pieces.Append(RunXml(item.Flag ? "✔ " : "□ ", size, muted ? style.MutedColor : style.BodyColor, paragraphBold, bodyFont, null));
                    break;
                case InlineObjectKind.Math:
                    pieces.Append(RunXml(Escape(item.Value ?? string.Empty), size, muted ? style.MutedColor : style.BodyColor, true, monoFont, null));
                    break;
                case InlineObjectKind.Image:
                    pieces.Append(RunXml(Escape(string.IsNullOrWhiteSpace(item.Alt) ? item.Value ?? string.Empty : item.Alt), size, style.MutedColor, paragraphBold, bodyFont, null));
                    break;
            }
            cursor = offset + 1;
        }
        if (cursor < content.Text.Length)
        {
            pieces.Append(RunXml(Escape(content.Text[cursor..]), size, muted ? style.MutedColor : style.BodyColor, paragraphBold, bodyFont, null));
        }
        return pieces.ToString();
    }

    private static string StyledRun(string text, InlineSpan span, int size, MarkdownExportStyle style, string color, string bodyFont, string monoFont, bool paragraphBold)
    {
        if (text.Length == 0) return string.Empty;
        var isCode = (span.Style & InlineStyle.Keyboard) != 0;
        var bold = paragraphBold || (span.Style & InlineStyle.Bold) != 0;
        var italic = (span.Style & InlineStyle.Italic) != 0;
        var strike = (span.Style & InlineStyle.Strikethrough) != 0;
        var underline = (span.Style & InlineStyle.Underline) != 0 || span.LinkIndex >= 0;
        return RunXml(Escape(text), size, color, bold,
            isCode ? monoFont : bodyFont,
            isCode ? ToHex(style.InlineCodeBackgroundColor) : null,
            italic, strike, underline);
    }

    private static void AppendCode(StringBuilder prose, CodeBlock code, MarkdownExportStyle style, int level)
    {
        var monoFont = FirstFamily(style.MonoFontFamily);
        var highlight = ToHex(style.CodeBackgroundColor);
        var lines = code.Code.Replace("\r\n", "\n").Split('\n');
        foreach (var line in lines)
        {
            prose.Append("<a:p><a:pPr marL=\"").Append(228600 * (level + 1))
                .Append("\" indent=\"0\"><a:lnSpc><a:spcPct val=\"115000\"/></a:lnSpc><a:buNone/></a:pPr>")
                .Append(RunXml(Escape(line.TrimEnd()), 1200, style.CodeForegroundColor, bold: false, monoFont, highlight))
                .Append("</a:p>");
        }
    }

    private static void AppendMath(List<PptxPicture> pictures, MathBlock math, MarkdownExportStyle style, List<byte[]> media)
    {
        var latex = math.Latex.Trim();
        if (latex.Length == 0) return;
        var bitmap = FormulaImage.TryRenderPng(latex, display: true, style.BodyFontSize, style.BodyColor, style.PageBackgroundColor, 2.0);
        if (bitmap is null) return;
        pictures.Add(new PptxPicture(bitmap.Png, Math.Max(1, bitmap.PixelWidth / 2), Math.Max(1, bitmap.PixelHeight / 2)));
    }

    private static void AppendTable(List<PptxPicture> pictures, TableBlock table, MarkdownExportStyle style, MarkdownExportDocument document, List<byte[]> media)
    {
        var picture = TryRenderFragment(RebuildTableMarkdown(table), document, style);
        if (picture is { } value)
        {
            pictures.Add(value);
        }
    }

    private static string RebuildTableMarkdown(TableBlock table)
    {
        var builder = new StringBuilder();
        var first = true;
        foreach (var row in table.Rows)
        {
            builder.Append("| ");
            var cellIndex = 0;
            foreach (var cell in row.Cells)
            {
                if (cellIndex > 0) builder.Append(" | ");
                builder.Append(cell.Text.Replace('\n', ' '));
                cellIndex++;
            }
            builder.Append(" |\n");
            if (row.IsHeader && first)
            {
                builder.Append("| ");
                for (var c = 0; c < cellIndex; c++)
                {
                    if (c > 0) builder.Append(" | ");
                    builder.Append("---");
                }
                builder.Append(" |\n");
            }
            first = false;
        }
        return builder.ToString();
    }

    private static PptxPicture? TryRenderFragment(string fragment, MarkdownExportDocument document, MarkdownExportStyle style)
    {
        try
        {
            var options = new MarkdownPngExportOptions { Width = 960, Height = 540, Scale = SlideRenderScale, DarkTheme = false, TrimToContent = false };
            using var frame = MarkdownPngRenderer.RenderFrame(new MarkdownExportDocument(fragment, document.FilePath), style, options, 960, 540, SlideRenderScale);
            var trimmed = MarkdownPngRenderer.TrimBottomPadding(frame, style.PageBackgroundColor, 16);
            byte[] png;
            int width;
            int height;
            try
            {
                png = PngCodec.Encode(trimmed);
                width = trimmed.Width;
                height = trimmed.Height;
            }
            finally
            {
                if (!ReferenceEquals(trimmed, frame)) trimmed.Dispose();
                frame.Dispose();
            }
            return new PptxPicture(png,
                Math.Max(1, (int)Math.Round(width / SlideRenderScale)),
                Math.Max(1, (int)Math.Round(height / SlideRenderScale)));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownPptxExporter] fragment render failed: {error.Message}", error);
            return null;
        }
    }

    private static string RunXml(string text, int sizeCentipoints, string color, bool bold, string? font, string? highlight,
        bool italic = false, bool strike = false, bool underline = false)
    {
        var builder = new StringBuilder();
        builder.Append("<a:r><a:rPr lang=\"zh-CN\" altLang=\"en-US\" sz=\"").Append(sizeCentipoints)
            .Append("\" b=\"").Append(bold ? '1' : '0')
            .Append("\" i=\"").Append(italic ? '1' : '0')
            .Append("\" u=\"").Append(underline ? "sng" : "none")
            .Append("\" strike=\"").Append(strike ? "sngStrike" : "noStrike")
            .Append("\" kern=\"1200\" dirty=\"0\">")
            .Append("<a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill>");
        if (highlight is not null)
        {
            builder.Append("<a:highlight><a:srgbClr val=\"").Append(highlight).Append("\"/></a:highlight>");
        }
        builder.Append("<a:latin typeface=\"").Append(Escape(font ?? "Calibri")).Append("\"/><a:ea typeface=\"").Append(Escape(font ?? string.Empty)).Append("\"/><a:cs typeface=\"").Append(Escape(font ?? string.Empty)).Append("\"/>");
        builder.Append("</a:rPr><a:t>").Append(text).Append("</a:t></a:r>");
        return builder.ToString();
    }

    private static string ProseBody(string paragraphs, bool autofit)
    {
        return "<a:bodyPr wrap=\"square\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"t\">" + (autofit ? "<a:normAutofit/>" : "") + "</a:bodyPr><a:lstStyle/>" + paragraphs;
    }

    private static string Paragraph(string text, int sizeCentipoints, string color, bool bold, MarkdownExportStyle style)
    {
        return "<a:p><a:pPr marL=\"0\" indent=\"0\"><a:lnSpc><a:spcPct val=\"118000\"/></a:lnSpc><a:buNone/></a:pPr>"
            + RunXml(text, sizeCentipoints, color, bold, FirstFamily(style.BodyFontFamily), null) + "</a:p>";
    }

    private static string TextBox(int id, int x, int y, int cx, int cy, string txBody)
    {
        return "<p:sp><p:nvSpPr><p:cNvPr id=\"" + id + "\" name=\"Shape " + id + "\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr>"
            + "<p:spPr><a:xfrm><a:off x=\"" + x + "\" y=\"" + y + "\"/><a:ext cx=\"" + cx + "\" cy=\"" + cy + "\"/></a:xfrm>"
            + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr>"
            + "<p:txBody>" + txBody + "</p:txBody></p:sp>";
    }

    private static string Picture(int id, string rid, int x, int y, int cx, int cy)
    {
        return "<p:pic><p:nvPicPr><p:cNvPr id=\"" + id + "\" name=\"Picture " + id + "\"/><p:cNvPicPr/><p:nvPr/></p:nvPicPr>"
            + "<p:blipFill><a:blip r:embed=\"" + rid + "\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill>"
            + "<p:spPr><a:xfrm><a:off x=\"" + x + "\" y=\"" + y + "\"/><a:ext cx=\"" + cx + "\" cy=\"" + cy + "\"/></a:xfrm>"
            + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>";
    }

    private static string SlideXml(string background, string shapes)
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<p:sld xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\" xmlns:p=\"" + P + "\">"
            + "<p:cSld><p:bg><p:bgPr><a:solidFill><a:srgbClr val=\"" + background + "\"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>"
            + "<p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
            + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>"
            + shapes + "</p:spTree></p:cSld>"
            + "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>";
    }

    private static (int Width, int Height) FitRect(int width, int height, int maxWidth, int maxHeight)
    {
        if (width <= 0 || height <= 0) return (1, 1);
        var scale = Math.Min(Math.Min((double)maxWidth / width, (double)maxHeight / height), 1);
        return (Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
    }

    private static byte[] EncodeCanvas(Bitmap content, MarkdownExportStyle style)
    {
        var platform = new HeadlessPlatform { DefaultScale = SlideRenderScale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions
        {
            Title = "slide",
            Size = new AwAUI.Size((int)SlideWidthLogical, (int)SlideHeightLogical)
        });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        using var host = new UIHost(window, renderer, new DefaultTextEngine(fonts), platform.Dispatcher);
        host.Root.Clock = clock;
        host.UseFluentTheme();
        var contentLogicalHeight = content.Height / SlideRenderScale;
        float fittedWidth;
        float fittedHeight;
        if (contentLogicalHeight <= SlideHeightLogical)
        {
            fittedWidth = SlideWidthLogical;
            fittedHeight = (float)contentLogicalHeight;
        }
        else
        {
            fittedHeight = SlideHeightLogical;
            fittedWidth = (float)(SlideWidthLogical * (SlideHeightLogical / contentLogicalHeight));
        }
        var root = new Div
        {
            Style = "width:100%;height:100%;display:flex;align-items:center;justify-content:center;background-color:" + style.PageBackgroundColor + ";",
            Children = [new Image { Source = ImageSource.FromBitmap(content), Width = fittedWidth, Height = fittedHeight, Alt = "slide" }]
        };
        host.Mount(root);
        window.Show();
        host.RequestFrame();
        byte[] png;
        try
        {
            for (var frame = 0; frame < 8; frame++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            var source = window.Framebuffer ?? throw new InvalidOperationException();
            var bitmap = new Bitmap(new AwAUI.PixelSize(source.Width, source.Height), source.Format);
            try
            {
                for (var y = 0; y < bitmap.Height; y++)
                {
                    source.GetRow(y).CopyTo(bitmap.GetRow(y));
                }
                png = PngCodec.Encode(bitmap);
            }
            finally
            {
                bitmap.Dispose();
            }
        }
        finally
        {
            window.Dispose();
        }
        return png;
    }

    private static void WritePackage(string path, List<PptxSlide> slides, List<byte[]> media)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? ".");
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var archive = ZipFile.Open(temporaryPath, ZipArchiveMode.Create))
            {
                WriteArchive(archive, slides, media);
            }
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void WriteArchive(ZipArchive archive, List<PptxSlide> slides, List<byte[]> media)
    {
            var slideRids = new List<string>();
            for (var i = 0; i < slides.Count; i++)
            {
                slideRids.Add($"rId{10 + i}");
            }
            WriteXmlPart(archive, "[Content_Types].xml", ContentTypes(slides.Count));
            WriteXmlPart(archive, "_rels/.rels", RootRels());
            WriteXmlPart(archive, "docProps/core.xml", CoreXml());
            WriteXmlPart(archive, "docProps/app.xml", AppXml(slides.Count));
            WriteXmlPart(archive, "ppt/presentation.xml", PresentationXml(slideRids));
            WriteXmlPart(archive, "ppt/_rels/presentation.xml.rels", PresentationRels(slideRids));
            WriteXmlPart(archive, "ppt/theme/theme1.xml", ThemeXml());
            WriteXmlPart(archive, "ppt/slideMasters/slideMaster1.xml", MasterXml());
            WriteXmlPart(archive, "ppt/slideMasters/_rels/slideMaster1.xml.rels", Rels(
                (RelSlideLayout, "../slideLayouts/slideLayout1.xml"),
                (RelTheme, "../theme/theme1.xml")));
            WriteXmlPart(archive, "ppt/slideLayouts/slideLayout1.xml", LayoutXml());
            WriteXmlPart(archive, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", Rels((RelSlideMaster, "../slideMasters/slideMaster1.xml")));
            for (var i = 0; i < slides.Count; i++)
            {
                WriteXmlPart(archive, $"ppt/slides/slide{i + 1}.xml", slides[i].Xml);
                var entries = new List<(string Type, string Target)> { (RelSlideLayout, "../slideLayouts/slideLayout1.xml") };
                foreach (var (_, name) in slides[i].Images)
                {
                    entries.Add((RelImage, $"../media/{name}"));
                }
                WriteXmlPart(archive, $"ppt/slides/_rels/slide{i + 1}.xml.rels", Rels(entries.ToArray()));
            }
            for (var i = 0; i < media.Count; i++)
            {
                WriteBytesPart(archive, $"ppt/media/image{i + 1}.png", media[i]);
            }
    }

    private static void WriteXmlPart(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void WriteBytesPart(ZipArchive archive, string name, byte[] content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(content, 0, content.Length);
    }

    private static string Rels(params (string Type, string Target)[] entries)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"").Append(PkgRel).Append("\">");
        for (var i = 0; i < entries.Length; i++)
        {
            builder.Append("<Relationship Id=\"rId").Append(i + 1).Append("\" Type=\"").Append(entries[i].Type).Append("\" Target=\"").Append(Escape(entries[i].Target)).Append("\"/>");
        }
        builder.Append("</Relationships>");
        return builder.ToString();
    }

    private static string ContentTypes(int slideCount)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
            .Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
            .Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>")
            .Append("<Default Extension=\"png\" ContentType=\"image/png\"/>")
            .Append("<Override PartName=\"/ppt/presentation.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml\"/>")
            .Append("<Override PartName=\"/ppt/slideMasters/slideMaster1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideMaster+xml\"/>")
            .Append("<Override PartName=\"/ppt/slideLayouts/slideLayout1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideLayout+xml\"/>")
            .Append("<Override PartName=\"/ppt/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.theme+xml\"/>");
        for (var i = 1; i <= slideCount; i++)
        {
            builder.Append("<Override PartName=\"/ppt/slides/slide").Append(i).Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slide+xml\"/>");
        }
        builder.Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>")
            .Append("<Override PartName=\"/docProps/app.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.extended-properties+xml\"/>")
            .Append("</Types>");
        return builder.ToString();
    }

    private static string RootRels()
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"" + PkgRel + "\">"
            + "<Relationship Id=\"rId1\" Type=\"" + R + "/officeDocument\" Target=\"ppt/presentation.xml\"/>"
            + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"
            + "<Relationship Id=\"rId3\" Type=\"" + R + "/extended-properties\" Target=\"docProps/app.xml\"/>"
            + "</Relationships>";
    }

    private static string CoreXml()
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" "
            + "xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" "
            + "xmlns:dcmitype=\"http://purl.org/dc/dcmitype/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
            + "<dc:title>Vex</dc:title><dc:creator>Vex</dc:creator><cp:revision>1</cp:revision></cp:coreProperties>";
    }

    private static string AppXml(int slideCount)
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\" "
            + "xmlns:vt=\"http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes\">"
            + "<Application>Vex</Application><Slides>" + slideCount + "</Slides></Properties>";
    }

    private static string PresentationXml(List<string> slideRids)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<p:presentation xmlns:a=\"").Append(A).Append("\" xmlns:r=\"").Append(R).Append("\" xmlns:p=\"").Append(P).Append("\">")
            .Append("<p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst><p:sldIdLst>");
        for (var i = 0; i < slideRids.Count; i++)
        {
            builder.Append("<p:sldId id=\"").Append(256 + i).Append("\" r:id=\"").Append(slideRids[i]).Append("\"/>");
        }
        builder.Append("</p:sldIdLst><p:sldSz cx=\"").Append(SlideWidthEmu).Append("\" cy=\"").Append(SlideHeightEmu)
            .Append("\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/>")
            .Append("<p:defaultTextStyle><a:defPPr><a:defRPr lang=\"zh-CN\"/></a:defPPr></p:defaultTextStyle></p:presentation>");
        return builder.ToString();
    }

    private static string PresentationRels(List<string> slideRids)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"").Append(PkgRel).Append("\">");
        builder.Append("<Relationship Id=\"rId1\" Type=\"").Append(RelSlideMaster).Append("\" Target=\"slideMasters/slideMaster1.xml\"/>");
        builder.Append("<Relationship Id=\"rId2\" Type=\"").Append(RelTheme).Append("\" Target=\"theme/theme1.xml\"/>");
        for (var i = 0; i < slideRids.Count; i++)
        {
            builder.Append("<Relationship Id=\"").Append(slideRids[i]).Append("\" Type=\"").Append(RelSlide).Append("\" Target=\"slides/slide").Append(i + 1).Append(".xml\"/>");
        }
        builder.Append("</Relationships>");
        return builder.ToString();
    }

    private static string MasterXml()
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<p:sldMaster xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\" xmlns:p=\"" + P + "\">"
            + "<p:cSld><p:bg><p:bgRef idx=\"1001\"><a:schemeClr val=\"bg1\"/></p:bgRef></p:bg>"
            + "<p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
            + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr></p:spTree></p:cSld>"
            + "<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>"
            + "<p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst>"
            + "<p:txStyles><p:titleStyle><a:lvl1pPr algn=\"l\"><a:defRPr sz=\"4000\" kern=\"1200\"/></a:lvl1pPr></p:titleStyle>"
            + "<p:bodyStyle><a:lvl1pPr marL=\"228600\" indent=\"-228600\"><a:buFont typeface=\"Arial\"/><a:buChar char=\"•\"/></a:lvl1pPr></p:bodyStyle>"
            + "<p:otherStyle><a:lvl1pPr marL=\"0\" indent=\"0\"><a:defRPr sz=\"1800\"/></a:lvl1pPr></p:otherStyle></p:txStyles></p:sldMaster>";
    }

    private static string LayoutXml()
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<p:sldLayout xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\" xmlns:p=\"" + P + "\" type=\"blank\" preserve=\"1\">"
            + "<p:cSld name=\"Blank\"><p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
            + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr></p:spTree></p:cSld>"
            + "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>";
    }

    private static string ThemeXml()
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<a:theme xmlns:a=\"" + A + "\" name=\"Vex\"><a:themeElements>"
            + "<a:clrScheme name=\"Vex\"><a:dk1><a:srgbClr val=\"000000\"/></a:dk1><a:lt1><a:srgbClr val=\"FFFFFF\"/></a:lt1>"
            + "<a:dk2><a:srgbClr val=\"44546A\"/></a:dk2><a:lt2><a:srgbClr val=\"E7E6E6\"/></a:lt2>"
            + "<a:accent1><a:srgbClr val=\"2E7D6B\"/></a:accent1><a:accent2><a:srgbClr val=\"C0504D\"/></a:accent2>"
            + "<a:accent3><a:srgbClr val=\"9BBB59\"/></a:accent3><a:accent4><a:srgbClr val=\"8064A2\"/></a:accent4>"
            + "<a:accent5><a:srgbClr val=\"4BACC6\"/></a:accent5><a:accent6><a:srgbClr val=\"F79646\"/></a:accent6>"
            + "<a:hlink><a:srgbClr val=\"0563C1\"/></a:hlink><a:folHlink><a:srgbClr val=\"954F72\"/></a:folHlink></a:clrScheme>"
            + "<a:fontScheme name=\"Vex\"><a:majorFont><a:latin typeface=\"Calibri Light\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont>"
            + "<a:minorFont><a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont></a:fontScheme>"
            + "<a:fmtScheme name=\"Vex\">"
            + "<a:fillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:gradFill rotWithShape=\"1\"><a:gsLst><a:gs pos=\"0\"><a:schemeClr val=\"phClr\"><a:tint val=\"50000\"/><a:satMod val=\"300000\"/></a:schemeClr></a:gs>"
            + "<a:gs pos=\"35000\"><a:schemeClr val=\"phClr\"><a:tint val=\"37000\"/><a:satMod val=\"300000\"/></a:schemeClr></a:gs>"
            + "<a:gs pos=\"100000\"><a:schemeClr val=\"phClr\"><a:tint val=\"15000\"/><a:satMod val=\"350000\"/></a:schemeClr></a:gs></a:gsLst><a:lin ang=\"16200000\" scaled=\"1\"/></a:gradFill>"
            + "<a:gradFill rotWithShape=\"1\"><a:gsLst><a:gs pos=\"0\"><a:schemeClr val=\"phClr\"><a:shade val=\"51000\"/><a:satMod val=\"130000\"/></a:schemeClr></a:gs>"
            + "<a:gs pos=\"100000\"><a:schemeClr val=\"phClr\"><a:shade val=\"98000\"/><a:satMod val=\"130000\"/></a:schemeClr></a:gs></a:gsLst><a:lin ang=\"16200000\" scaled=\"0\"/></a:gradFill></a:fillStyleLst>"
            + "<a:lnStyleLst>"
            + "<a:ln w=\"9525\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"><a:shade val=\"95000\"/><a:satMod val=\"105000\"/></a:schemeClr></a:solidFill><a:prstDash val=\"solid\"/></a:ln>"
            + "<a:ln w=\"25400\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln>"
            + "<a:ln w=\"38100\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln></a:lnStyleLst>"
            + "<a:effectStyleLst><a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle>"
            + "<a:effectStyle><a:effectLst><a:outerShdw blurRad=\"40000\" dist=\"23000\" dir=\"5400000\" rotWithShape=\"0\"><a:srgbClr val=\"000000\"><a:alpha val=\"35000\"/></a:srgbClr></a:outerShdw></a:effectLst></a:effectStyle></a:effectStyleLst>"
            + "<a:bgFillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:gradFill rotWithShape=\"1\"><a:gsLst><a:gs pos=\"0\"><a:schemeClr val=\"phClr\"><a:tint val=\"40000\"/><a:satMod val=\"350000\"/></a:schemeClr></a:gs>"
            + "<a:gs pos=\"100000\"><a:schemeClr val=\"phClr\"><a:tint val=\"45000\"/><a:shade val=\"99000\"/><a:satMod val=\"350000\"/></a:schemeClr></a:gs></a:gsLst><a:lin ang=\"5400000\" scaled=\"0\"/></a:gradFill>"
            + "<a:gradFill rotWithShape=\"1\"><a:gsLst><a:gs pos=\"0\"><a:schemeClr val=\"phClr\"><a:shade val=\"20000\"/><a:satMod val=\"255000\"/></a:schemeClr></a:gs>"
            + "<a:gs pos=\"100000\"><a:schemeClr val=\"phClr\"><a:shade val=\"78000\"/><a:satMod val=\"300000\"/></a:schemeClr></a:gs></a:gsLst><a:lin ang=\"5400000\" scaled=\"0\"/></a:gradFill></a:bgFillStyleLst>"
            + "</a:fmtScheme></a:themeElements><a:objectDefaults/><a:extraClrSchemeLst/></a:theme>";
    }

    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '&': builder.Append("&amp;"); break;
                case '<': builder.Append("&lt;"); break;
                case '>': builder.Append("&gt;"); break;
                case '"': builder.Append("&quot;"); break;
                case '\'': builder.Append("&apos;"); break;
                default:
                    if (ch >= ' ' || ch == '\t') builder.Append(ch);
                    break;
            }
        }
        return builder.ToString();
    }

    private static string ToHex(string color) => MarkdownExportStyle.ToOpaqueHex(color).TrimStart('#');

    private static string FirstFamily(string fontFamily)
    {
        foreach (var family in fontFamily.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = family.Trim('\'', '"');
            if (normalized.Length > 0) return normalized;
        }
        return "Calibri";
    }

    private sealed record PptxSlide(string Xml, List<(string Rid, string Name)> Images);

    private sealed record PptxPicture(byte[] Png, int WidthPx, int HeightPx);
}
