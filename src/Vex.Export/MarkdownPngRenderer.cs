using System.Globalization;
using AwA.Arc;
using AwAUI.Graphics;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI.Themes;

namespace Vex.Export;

public static class MarkdownPngRenderer
{
    public const int MaxDimension = 8192;

    public static void Render(
        MarkdownExportDocument document,
        string path,
        MarkdownExportStyle? exportStyle = null,
        MarkdownPngExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        options ??= new MarkdownPngExportOptions();
        var width = Math.Clamp(options.Width, 1, MaxDimension);
        var height = Math.Clamp(options.Height, 1, MaxDimension);
        var scale = double.IsFinite(options.Scale) && options.Scale > 0 ? Math.Min(options.Scale, 4) : 1;

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? ".");
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var frame = RenderFrame(document, exportStyle, options, width, height, scale);
            PngCodec.Save(frame, temporaryPath);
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

    private static Bitmap RenderFrame(
        MarkdownExportDocument document,
        MarkdownExportStyle? exportStyle,
        MarkdownPngExportOptions options,
        int width,
        int height,
        double scale)
    {
        var style = exportStyle ?? MarkdownExportStyle.Resolve(null, null);
        var platform = new HeadlessPlatform { DefaultScale = scale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions
        {
            Title = options.Title,
            Size = new AwAUI.Size(width, height),
        });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();

        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, CreateTextEngine(style))
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                host.UseFluentTheme();
            },
        };

        using var session = lifetime.Attach(new MarkdownExportApplication(document, style, options), []);

        for (var frame = 0; frame < 8; frame++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }

        return window.Framebuffer ?? throw new InvalidOperationException("No frame was rendered.");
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

    private sealed class MarkdownExportApplication(
        MarkdownExportDocument document,
        MarkdownExportStyle style,
        MarkdownPngExportOptions options) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            if (Lifetime is not SingleViewApplicationLifetime singleView)
            {
                return;
            }

            var imageBaseUri = ResolveImageBaseUri(document.FilePath);
            var markdown = new Markdown
            {
                Text = document.Markdown,
                FontSize = style.BodyFontSize,
                ImageBaseUri = imageBaseUri,
            };

            if (markdown.View is { } view)
            {
                view.Theme = options.DarkTheme ? StreamMarkTheme.Dark : StreamMarkTheme.Light;
            }

            singleView.MainView = markdown;
        }

        private static string? ResolveImageBaseUri(string? documentPath)
        {
            if (string.IsNullOrWhiteSpace(documentPath))
            {
                return null;
            }

            var directory = Path.GetDirectoryName(Path.GetFullPath(documentPath));
            return string.IsNullOrWhiteSpace(directory)
                ? null
                : "file:///" + directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
        }
    }
}
