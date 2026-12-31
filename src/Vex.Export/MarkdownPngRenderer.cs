using AwA.Arc;
using AwAUI.Graphics;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Themes;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.FormulaMath;

namespace Vex.Export;

public static class MarkdownPngRenderer
{
    public const int MaxDimension = 8192;

    public static void Render(
        MarkdownExportDocument document,
        string path,
        MarkdownExportStyle? exportStyle = null,
        MarkdownPngExportOptions? options = null,
        MarkdownWatermarkOptions? watermark = null,
        object? markdownStyle = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        options ??= new MarkdownPngExportOptions();
        var style = exportStyle ?? MarkdownExportStyle.Resolve(null, null);
        var width = Math.Clamp(options.Width, 1, MaxDimension);
        var height = Math.Clamp(options.Height, 1, MaxDimension);
        var scale = double.IsFinite(options.Scale) && options.Scale > 0 ? Math.Min(options.Scale, 4) : 1;

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? ".");
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using var frame = RenderFrame(document, exportStyle, options, width, height, scale, watermark: watermark, markdownStyle: AsMarkdownStyle(markdownStyle));
            using var trimmed = options.TrimToContent
                ? TrimBottomPadding(frame, options.DarkTheme ? "#202020" : style.PageBackgroundColor, (int)Math.Round(24 * scale))
                : frame;
            PngCodec.Save(trimmed, temporaryPath);
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    internal static StreamMark.AwAUI.Rendering.MarkdownStyle? AsMarkdownStyle(object? value) =>
        value as StreamMark.AwAUI.Rendering.MarkdownStyle;

    internal static Bitmap RenderFrame(
        MarkdownExportDocument document,
        MarkdownExportStyle? exportStyle,
        MarkdownPngExportOptions options,
        int width,
        int height,
        double scale,
        PdfTextLayer? textLayer = null,
        MarkdownWatermarkOptions? watermark = null,
        StreamMark.AwAUI.Rendering.MarkdownStyle? markdownStyle = null)
    {
        var style = exportStyle ?? MarkdownExportStyle.Resolve(null, null);
        if (Math.Ceiling(width * scale) * Math.Ceiling(height * scale) > 64_000_000)
            throw new ArgumentOutOfRangeException(nameof(options));
        var platform = new HeadlessPlatform { DefaultScale = scale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions
        {
            Title = options.Title,
            Size = new AwAUI.Size(width, height),
        });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();

        var sourceUri = document.FilePath is null ? null : new Uri(Path.GetFullPath(document.FilePath));
        using var images = new ImagePipeline(new ImagePipelineOptions
        {
            Policy = new ImagePolicy
            {
                AllowedFileRoots = sourceUri is null ? [] : [Path.GetDirectoryName(sourceUri.LocalPath)!],
                AutoLoadHttps = false
            }
        });
        var baseUri = sourceUri is null ? null : new Uri(sourceUri, ".").AbsoluteUri;
        var hasLocalImages = PreloadLocalImages(document.Markdown, baseUri, images, (int)Math.Ceiling(Math.Max(1, width - 48) * scale));
        var hasMath = HasMath(document.Markdown);
        using var host = new UIHost(window, renderer, CreateTextEngine(style), platform.Dispatcher);
        host.Root.Clock = clock;
        host.UseFluentTheme();
        var selection = default(StreamMark.AwAUI.Selection.ISelectionHost?);
        var extraPlugins = MarkdownDocumentExporter.DiagramPlugins?.Invoke() ?? [];
        var markdown = new Markdown
        {
            Text = document.Markdown,
            FontSize = style.BodyFontSize,
            Services = new MarkdownServices
            {
                Images = images,
                Plugins = [.. Markdown.DefaultServices.Plugins, .. extraPlugins],
                Math = FormulaRenderer.Instance,
                CodeBlocks = new CodeBlockOptions { ShowDownload = false },
                ContextMenu = false,
            },
            ImageBaseUri = baseUri,
            InlineStyle = "flex-shrink:0;width:100%;",
            OnReady = component =>
            {
                if (component.View is { } view)
                {
                    selection = view;
                    view.Theme = options.DarkTheme ? StreamMarkTheme.Dark : StreamMarkTheme.Light;
                }
            }
        };
        var viewport = new Ref<Element>();
        var scroller = new Div
        {
            Ref = viewport,
            Style = "width:100%;height:100%;display:flex;flex-direction:column;overflow-y:auto;scrollbar-width:none;padding:24px;background-color:" +
                (options.DarkTheme ? "#202020" : style.PageBackgroundColor) + ";",
            Children = [markdown]
        };
        if (markdownStyle is not null)
        {
            markdown.StyleOverride = markdownStyle;
        }
        var root = watermark is { Enabled: true }
            ? new Div
            {
                Style = "width:100%;height:100%;position:relative;",
                Children = [scroller, BuildWatermarkLayer(watermark, width, height)]
            }
            : scroller;
        host.Mount(root);
        window.Show();
        host.RequestFrame();
        void Draw()
        {
            for (var frame = 0; frame < 8; frame++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            if (hasLocalImages)
            {
                for (var settle = 0; settle < 2; settle++)
                {
                    Thread.Sleep(5);
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            if (hasMath)
            {
                for (var settle = 0; settle < 12; settle++)
                {
                    Thread.Sleep(15);
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
        }
        Draw();
        var scroll = viewport.Current!.ScrollController;
        var source = window.Framebuffer ?? throw new InvalidOperationException();
        var pixelHeight = source.Height + (int)Math.Round(scroll.MaxOffset.Y * scale);
        if ((long)source.Width * pixelHeight > 64_000_000) throw new ArgumentOutOfRangeException(nameof(document));
        var bitmap = new Bitmap(new AwAUI.PixelSize(source.Width, pixelHeight), source.Format);
        var copied = 0;
        try
        {
            while (copied < pixelHeight)
            {
                var offset = (int)Math.Round(scroll.OffsetY * scale);
                var end = Math.Min(pixelHeight, offset + source.Height);
                if (end <= copied) throw new IOException(nameof(scroll.OffsetY));
                if (textLayer is not null && selection is not null) textLayer.Add(selection, offset, copied, end);
                for (var y = copied; y < end; y++)
                    source.GetRow(y - offset).CopyTo(bitmap.GetRow(y));
                copied = end;
                if (copied >= pixelHeight) break;
                scroll.JumpTo(0, Math.Min(scroll.MaxOffset.Y, copied / scale));
                Draw();
                source = window.Framebuffer ?? throw new InvalidOperationException();
            }
            return bitmap;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Export] {error}", error);
            bitmap.Dispose();
            throw;
        }
        finally
        {
            window.Dispose();
        }
    }

    public static Bitmap TrimBottomPadding(Bitmap source, string backgroundColorHex, int keepPadding)
    {
        var background = ParseColor(backgroundColorHex);
        var bgra = source.Format == PixelFormat.Bgra8888;
        var bytesPerPixel = 4;
        var tolerance = 6;
        var lastContentRow = -1;
        for (var y = source.Height - 1; y >= 0; y--)
        {
            if (!RowMatchesBackground(source.GetRow(y), background, bytesPerPixel, bgra, tolerance))
            {
                lastContentRow = y;
                break;
            }
        }
        if (lastContentRow < 0)
        {
            return source;
        }
        var trimmedHeight = Math.Min(source.Height, lastContentRow + 1 + Math.Max(0, keepPadding));
        if (trimmedHeight >= source.Height)
        {
            return source;
        }
        var trimmed = new Bitmap(new AwAUI.PixelSize(source.Width, trimmedHeight), source.Format);
        try
        {
            for (var y = 0; y < trimmedHeight; y++)
            {
                source.GetRow(y).CopyTo(trimmed.GetRow(y));
            }
            return trimmed;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Export] {error}", error);
            trimmed.Dispose();
            throw;
        }
    }

    private static bool RowMatchesBackground(Span<byte> row, (byte R, byte G, byte B) background, int bytesPerPixel, bool bgra, int tolerance)
    {
        for (var x = 0; x + bytesPerPixel <= row.Length; x += bytesPerPixel)
        {
            var r = bgra ? row[x + 2] : row[x];
            var g = row[x + 1];
            var b = bgra ? row[x] : row[x + 2];
            if (Math.Abs(r - background.R) > tolerance
                || Math.Abs(g - background.G) > tolerance
                || Math.Abs(b - background.B) > tolerance)
            {
                return false;
            }
        }
        return true;
    }

    private static (byte R, byte G, byte B) ParseColor(string hex)
    {
        var value = hex.TrimStart('#');
        if (value.Length == 3)
        {
            value = string.Concat(value[0].ToString(), value[0].ToString(), value[1].ToString(), value[1].ToString(), value[2].ToString(), value[2].ToString());
        }
        var number = Convert.ToInt32(value, 16);
        return ((byte)((number >> 16) & 0xFF), (byte)((number >> 8) & 0xFF), (byte)(number & 0xFF));
    }

    private const int WatermarkTileWidth = 280;
    private const int WatermarkTileHeight = 180;
    private const int MaxWatermarkTileColumns = 24;
    private const int MaxWatermarkTileRows = 40;

    private static Div BuildWatermarkLayer(MarkdownWatermarkOptions watermark, int width, int height)
    {
        var columns = Math.Min((width + WatermarkTileWidth - 1) / WatermarkTileWidth, MaxWatermarkTileColumns);
        var tileWidth = (width + columns - 1) / columns;
        var rows = Math.Min((height + WatermarkTileHeight - 1) / WatermarkTileHeight, MaxWatermarkTileRows);
        var tiles = new Div[columns * rows];
        for (var i = 0; i < tiles.Length; i++)
        {
            tiles[i] = new Div
            {
                Style = FormattableString.Invariant(
                    $"height:{WatermarkTileHeight}px;width:{tileWidth}px;display:flex;justify-content:center;align-items:center;flex-shrink:0;"),
                Children = [new AwAUI.UI.Text(watermark.Text!)
                {
                    Style = watermark.TextStyle() + FormattableString.Invariant(
                        $"max-width:{tileWidth - 10}px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;transform:rotate(-24deg);")
                }]
            };
        }
        return new Div
        {
            Style = "position:absolute;inset:0;overflow:hidden;pointer-events:none;display:flex;flex-wrap:wrap;align-content:flex-start;",
            Children = [.. tiles]
        };
    }

    private static TextEngine CreateTextEngine(MarkdownExportStyle style)
    {
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        var fontFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "Fonts",
            "msyh.ttc");
        if (File.Exists(fontFile))
        {
            try
            {
                fonts.RegisterFile(fontFile);
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownPngRenderer] {ex}", ex);
            }
        }

        var primary = ResolvePrimaryFontFamily(style.BodyFontFamily);
        var monospace = ResolvePrimaryFontFamily(style.MonoFontFamily);
        foreach (string generic in new[] { "sans-serif", "system-ui", "ui-sans-serif", "serif" })
        {
            fonts.SetGenericFamily(generic, primary);
        }

        foreach (string generic in new[] { "monospace", "ui-monospace" })
        {
            fonts.SetGenericFamily(generic, monospace);
        }

        return new DefaultTextEngine(fonts);
    }

    private static string ResolvePrimaryFontFamily(string fontFamily)
    {
        foreach (var family in fontFamily.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = family.Trim('\'', '"');
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                return normalized;
            }
        }

        return "Microsoft YaHei UI";
    }

    private static bool HasMath(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown) || !markdown.Contains('$')) return false;
        try
        {
            return HasMath(MarkdownParser.Parse(markdown));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownPngRenderer.HasMath] {error.Message}", error);
            return false;
        }
    }

    private static bool HasMath(IEnumerable<MarkdownBlock> blocks)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case MathBlock:
                    return true;
                case ParagraphBlock paragraph:
                    if (HasMathInline(paragraph.Content)) return true;
                    break;
                case HeadingBlock heading:
                    if (HasMathInline(heading.Content)) return true;
                    break;
                case TableBlock table:
                    foreach (var row in table.Rows)
                    {
                        foreach (var cell in row.Cells)
                        {
                            if (HasMathInline(cell)) return true;
                        }
                    }
                    break;
                case QuoteBlock quote:
                    if (HasMath(quote.Children)) return true;
                    break;
                case AlertBlock alert:
                    if (HasMath(alert.Children)) return true;
                    break;
                case ListBlock list:
                    foreach (var item in list.Items)
                    {
                        if (HasMath(item.Children)) return true;
                    }
                    break;
                case DefinitionListBlock definitions:
                    foreach (var entry in definitions.Items)
                    {
                        foreach (var term in entry.Terms)
                        {
                            if (HasMathInline(term)) return true;
                        }
                        if (HasMath(entry.Definitions)) return true;
                    }
                    break;
                case CustomContainerBlock container:
                    if (HasMath(container.Children)) return true;
                    break;
                case HtmlBoxBlock htmlBox:
                    if (HasMath(htmlBox.Children)) return true;
                    break;
            }
        }
        return false;
    }

    private static bool HasMathInline(InlineContent content)
    {
        foreach (var obj in content.Objects)
        {
            if (obj.Kind == InlineObjectKind.Math) return true;
        }
        return false;
    }

    private static bool PreloadLocalImages(string markdown, string? baseUri, ImagePipeline images, int decodeWidth)
    {
        if (string.IsNullOrEmpty(baseUri) || string.IsNullOrWhiteSpace(markdown)) return false;
        var span = markdown.AsSpan();
        if (!span.Contains("![", StringComparison.Ordinal) && !span.Contains("<img", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        HashSet<string>? urls = null;
        CollectImageUrls(MarkdownParser.Parse(markdown), baseUri, ref urls);
        if (urls is null || urls.Count == 0) return false;
        foreach (var url in urls)
        {
            try
            {
                var result = images.LoadAsync(url, decodeWidth).GetAwaiter().GetResult();
                result.Lease?.Dispose();
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownPngRenderer.Preload] {error.Message}", error);
            }
        }
        return true;
    }

    private static void CollectImageUrls(IEnumerable<MarkdownBlock> blocks, string baseUri, ref HashSet<string>? urls)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case ParagraphBlock p:
                    CollectInlineImages(p.Content, baseUri, ref urls);
                    break;
                case HeadingBlock h:
                    CollectInlineImages(h.Content, baseUri, ref urls);
                    break;
                case TableBlock t:
                    foreach (var row in t.Rows)
                    {
                        foreach (var cell in row.Cells) CollectInlineImages(cell, baseUri, ref urls);
                    }
                    break;
                case QuoteBlock q:
                    CollectImageUrls(q.Children, baseUri, ref urls);
                    break;
                case AlertBlock a:
                    CollectImageUrls(a.Children, baseUri, ref urls);
                    break;
                case ListBlock l:
                    foreach (var item in l.Items) CollectImageUrls(item.Children, baseUri, ref urls);
                    break;
                case CustomContainerBlock c:
                    CollectImageUrls(c.Children, baseUri, ref urls);
                    break;
                case HtmlBoxBlock b:
                    CollectImageUrls(b.Children, baseUri, ref urls);
                    break;
            }
        }
    }

    private static void CollectInlineImages(InlineContent content, string baseUri, ref HashSet<string>? urls)
    {
        foreach (var obj in content.Objects)
        {
            if (obj.Kind != InlineObjectKind.Image || string.IsNullOrWhiteSpace(obj.Value)) continue;
            var resolved = MarkdownServices.ResolveImageUrl(obj.Value, baseUri);
            if (resolved.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                urls ??= new HashSet<string>(StringComparer.Ordinal);
                urls.Add(resolved);
            }
        }
    }

}
