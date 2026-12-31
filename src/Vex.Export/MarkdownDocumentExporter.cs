namespace Vex.Export;

public sealed record ExportRasterImage(byte[] Bytes, int Width, int Height);

public static class MarkdownDocumentExporter
{
    public static Func<StreamMark.AwAUI.Plugins.IMarkdownPlugin[]>? DiagramPlugins { get; set; }

    public static Func<string, ExportRasterImage?>? MermaidImageProvider { get; set; }

    public static void ExportMarkdown(
        string markdown,
        ExportKind kind,
        string savePath)
    {
        ExportMarkdown(markdown, kind, style: null, savePath);
    }

    public static void ExportMarkdown(
        string markdown,
        ExportKind kind,
        MarkdownWatermarkOptions watermark,
        string savePath)
    {
        Export(new MarkdownExportDocument(markdown), kind, savePath, MarkdownExportStyle.Resolve(null, null), watermark);
    }

    public static void ExportMarkdown(
        string markdown,
        ExportKind kind,
        string? themeName,
        string savePath,
        string? typographySize = null)
    {
        Export(
            new MarkdownExportDocument(markdown),
            kind,
            savePath,
            MarkdownExportStyle.Resolve(themeName, typographySize));
    }

    public static void ExportMarkdown(
        string markdown,
        ExportKind kind,
        MarkdownExportStyle? style,
        string savePath)
    {
        Export(new MarkdownExportDocument(markdown), kind, savePath, style);
    }

    public static void ExportFile(
        string markdownFilePath,
        ExportKind kind,
        string savePath)
    {
        ExportFile(markdownFilePath, kind, style: null, savePath);
    }

    public static void ExportFile(
        string markdownFilePath,
        ExportKind kind,
        string? themeName,
        string savePath,
        string? typographySize = null)
    {
        Export(
            CreateDocumentFromFile(markdownFilePath),
            kind,
            savePath,
            MarkdownExportStyle.Resolve(themeName, typographySize));
    }

    public static void ExportFile(
        string markdownFilePath,
        ExportKind kind,
        MarkdownExportStyle? style,
        string savePath)
    {
        Export(CreateDocumentFromFile(markdownFilePath), kind, savePath, style);
    }

    public static void Export(
        MarkdownExportDocument document,
        ExportKind kind,
        string savePath,
        MarkdownExportStyle? style = null,
        MarkdownWatermarkOptions? watermark = null,
        PptxExportMode pptxMode = PptxExportMode.Image,
        object? markdownStyle = null,
        bool dark = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(savePath);

        switch (kind)
        {
            case ExportKind.Png:
                ExportPng(document, savePath, style, null, watermark, markdownStyle);
                break;
            case ExportKind.Word:
                ExportWord(document, savePath, style, watermark);
                break;
            case ExportKind.Pdf:
                MarkdownPdfRenderer.Render(document, savePath, style, watermark, markdownStyle, dark);
                break;
            case ExportKind.PowerPoint:
                MarkdownPptxExporter.Export(document, savePath, style, pptxMode, watermark, markdownStyle, dark);
                break;
            case ExportKind.Html:
                throw new NotSupportedException($"Export kind {kind} is not available in Vex.Export.");
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported Markdown export kind.");
        }
    }

    public static void Export(
        MarkdownExportDocument document,
        ExportKind kind,
        string? themeName,
        string savePath,
        string? typographySize = null)
    {
        Export(document, kind, savePath, MarkdownExportStyle.Resolve(themeName, typographySize));
    }

    public static void ExportPng(
        MarkdownExportDocument document,
        string path,
        MarkdownExportStyle? style = null,
        MarkdownPngExportOptions? options = null,
        MarkdownWatermarkOptions? watermark = null,
        object? markdownStyle = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        MarkdownPngRenderer.Render(document, path, style, options, watermark, markdownStyle);
    }

    public static void ExportWord(MarkdownExportDocument document, string path, MarkdownExportStyle? style = null, MarkdownWatermarkOptions? watermark = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        MarkdownDocxExporter.Export(document, path, style ?? MarkdownExportStyle.Resolve(null, null), watermark);
    }

    private static MarkdownExportDocument CreateDocumentFromFile(string markdownFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(markdownFilePath);

        return new MarkdownExportDocument(
            File.ReadAllText(markdownFilePath),
            markdownFilePath);
    }
}
