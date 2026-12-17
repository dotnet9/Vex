using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

public sealed class IncrementalTextPresenter : TextPresenter
{
        public static readonly StyledProperty<double> ParagraphLineHeightProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, double>(nameof(ParagraphLineHeight), 30.4);

    public double ParagraphLineHeight
    {
        get => GetValue(ParagraphLineHeightProperty);
        set => SetValue(ParagraphLineHeightProperty, value);
    }

    private double EffectiveParagraphLineHeight =>
        double.IsFinite(ParagraphLineHeight) && ParagraphLineHeight > 0 ? ParagraphLineHeight :
        double.IsFinite(LineHeight) && LineHeight > 0 ? LineHeight : 30.4;

        public static readonly StyledProperty<string?> ImageUrlProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, string?>(nameof(ImageUrl));

    public string? ImageUrl
    {
        get => GetValue(ImageUrlProperty);
        set => SetValue(ImageUrlProperty, value);
    }

        public static readonly StyledProperty<string?> ImageBasePathProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, string?>(nameof(ImageBasePath));

    public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

        private Bitmap? _resolvedImage;
    private string? _resolvedImageUrl;
    private string? _resolvedImageBasePath;
    private string composed = string.Empty;
    private int imageStartForRender;

        private IncrementalTextLayout? _authoritative;

    private TextRunCache? _authoritativeCache;

        private double _lastConstraint;

    private readonly List<(int Start, int Length, IBrush Brush)> _searchHighlights = [];

    internal MarkdownSearchHighlightUnderlay? HighlightUnderlay { get; set; }

    public IReadOnlyList<(int Start, int Length, IBrush Brush)> SearchHighlights => _searchHighlights;

    public void ApplySearchHighlights(IReadOnlyList<(int Start, int Length, IBrush Brush)> highlights)
    {
        _searchHighlights.Clear();
        _searchHighlights.AddRange(highlights);
        HighlightUnderlay?.InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _lastConstraint = availableSize.Width;
        return base.MeasureOverride(availableSize);
    }

    protected override TextLayout CreateTextLayout()
    {
        var text = ComposeText(Text ?? string.Empty, Math.Clamp(CaretIndex, 0, Text?.Length ?? 0), PreeditText);
        if (string.IsNullOrEmpty(text) || !double.IsFinite(_lastConstraint) || _lastConstraint <= 0)
        {
            _authoritative = null;
            _authoritativeCache?.Dispose();
            _authoritativeCache = null;
            return base.CreateTextLayout();
        }

        
        
        
        
        Bitmap? inlineImage = null;
        var layoutText = text;
        var imageStart = -1;
        var imageSyntaxLength = 0;
        composed = text;
        imageStartForRender = -1;
        if (ImageUrl is { } imageUrl)
        {
            imageStart = text.IndexOf("![", StringComparison.Ordinal);
            if (imageStart >= 0)
            {
                var close = text.IndexOf(')', imageStart);
                if (close > imageStart)
                {
                    imageSyntaxLength = close - imageStart + 1;
                    inlineImage = ResolveInlineImage(imageUrl);
                    if (inlineImage is not null)
                    {
                        layoutText = text.Remove(imageStart, imageSyntaxLength).Insert(imageStart, "\uFFFC");
                        imageStartForRender = imageStart;
                    }
                }
            }
        }

        if (string.IsNullOrEmpty(PreeditText))
        {
            _authoritativeCache?.Dispose();
            _authoritativeCache = new TextRunCache();
            _authoritative = new IncrementalTextLayout();
            var runProps = new GenericTextRunProperties(
                new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
                fontRenderingEmSize: FontSize, foregroundBrush: Foreground, cultureInfo: CultureInfo.CurrentCulture);
            var fixedProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping, EffectiveParagraphLineHeight);
            var naturalProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping);
            if (inlineImage is not null)
            {
                _authoritative.Format(new ImagePlaceholderSource(layoutText, runProps, inlineImage, imageStart, imageSyntaxLength, _lastConstraint),
                    layoutText.Length, _lastConstraint, fixedProps, naturalProps, 0, _authoritativeCache);
            }
            else
            {
                _authoritative.Format(new PresenterTextSource(text, runProps), text.Length, _lastConstraint, fixedProps, naturalProps, 0, _authoritativeCache);
            }
        }
        else
        {
            _authoritative = null;
        }

        
        
        var drawWidth = ResolveMatchingMaxWidth(layoutText.Length > 0 ? layoutText : text);

        
        
        var layout = new TextLayout(
            layoutText,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
            FontSize,
            Foreground,
            TextAlignment,
            TextWrapping.Wrap,
            null,
            null,
            FlowDirection,
            drawWidth,
            double.PositiveInfinity,
            LineHeight,
            LetterSpacing,
            0,
            FontFeatures,
            null,
            new TextRunCache());
        return layout;
    }

        public void RefreshExternalInputs()
    {
        
        if (!string.Equals(_resolvedImageUrl, ImageUrl, StringComparison.Ordinal)
            || !string.Equals(_resolvedImageBasePath, ImageBasePath, StringComparison.Ordinal))
        {
            _resolvedImage?.Dispose();
            _resolvedImage = null;
            _resolvedImageUrl = ImageUrl;
            _resolvedImageBasePath = ImageBasePath;
        }
        InvalidateTextLayout();
    }

        private Bitmap? ResolveInlineImage(string url)
    {
        if (_resolvedImage is not null) return _resolvedImage;
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var remote) && remote.Scheme is "http" or "https")
            {
                return null; 
            }
            var baseDir = ImageBasePath is { } bp
                ? (File.Exists(bp) ? Path.GetDirectoryName(bp) ?? bp : bp)
                : null;
            var path = Path.IsPathRooted(url) ? url
                : baseDir is not null ? Path.GetFullPath(Path.Combine(baseDir, url)) : url;
            if (!File.Exists(path)) return null;
            if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                using var png = new MemoryStream(CodeWF.Avalonia.Markdown.MarkdownSvgRasterizer.RenderToPngBytes(File.ReadAllBytes(path)));
                _resolvedImage = new Bitmap(png);
            }
            else
            {
                using var stream = File.OpenRead(path);
                _resolvedImage = new Bitmap(stream);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[IncrementalTextPresenter] {ex}", ex);
            _resolvedImage = null;
        }
        return _resolvedImage;
    }

        private double ResolveMatchingMaxWidth(string text)
    {
        if (_authoritative is null || _authoritative.TextLines.Count == 0)
        {
            return _lastConstraint;
        }

        var expected = _authoritative.TextLines
            .Select(line => line.FirstTextSourceIndex)
            .ToList();

        var totalChars = expected[^1] + _authoritative.TextLines[^1].Length;
        double lo = Math.Max(1, totalChars * 0.6);
        double hi = Math.Max(expected.Count > 1 ? _authoritative.TextLines[0].Width * 2.5 : lo + 100, _lastConstraint * 1.5);

        
        if (ProbeMatches(text, _lastConstraint, expected))
        {
            return _lastConstraint;
        }

        for (var i = 0; i < 16; i++)
        {
            var mid = (lo + hi) / 2;
            if (ProbeMatches(text, mid, expected)) hi = mid; else lo = mid;
        }

        return hi;
    }

        private bool ProbeMatches(string text, double maxWidth, System.Collections.Generic.List<int> expectedStarts)
    {
        var probe = new TextLayout(
            text,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
            FontSize,
            Foreground,
            TextAlignment,
            TextWrapping.Wrap,
            null,
            null,
            FlowDirection,
            maxWidth,
            double.PositiveInfinity,
            ParagraphLineHeight,
            LetterSpacing,
            0,
            FontFeatures,
            null,
            new TextRunCache());
        var actual = probe.TextLines.Select(line => line.FirstTextSourceIndex).ToList();
        probe.Dispose();
        if (actual.Count != expectedStarts.Count) return false;
        for (var i = 0; i < actual.Count; i++)
        {
            if (actual[i] != expectedStarts[i]) return false;
        }
        return true;
    }

        public Rect? GetImagePlaceholderRect()
    {
        if (_resolvedImage is null || _authoritative is null || imageStartForRender < 0) return null;
        var rect = _authoritative.HitTestTextPosition(Math.Clamp(imageStartForRender, 0, composed.Length));
        var scale = Math.Min(1, _lastConstraint / Math.Max(1, _resolvedImage.PixelSize.Width));
        var w = Math.Max(1, _resolvedImage.PixelSize.Width * scale);
        var h = Math.Max(1, _resolvedImage.PixelSize.Height * scale);
        var yBase = rect.Top + Math.Max(0, (rect.Height - h) / 2);
        return new Rect(new Point(rect.Left, yBase), new Size(w, h));
    }

        public Bitmap? ResolvedImage => _resolvedImage;

        private static string ComposeText(string text, int caret, string? preedit)
    {
        if (string.IsNullOrEmpty(preedit)) return text;
        var at = Math.Clamp(caret, 0, text.Length);
        return text.Insert(at, preedit);
    }
}

internal sealed class PresenterTextSource(string text, GenericTextRunProperties props) : ITextSource
{
    public TextRun? GetTextRun(int textSourceIndex) => textSourceIndex < text.Length
        ? new TextCharacters(text.AsMemory(textSourceIndex), props)
        : null;
}

internal sealed class MarkdownSearchHighlightUnderlay : Control
{
    private readonly IncrementalTextPresenter _presenter;

    public MarkdownSearchHighlightUnderlay(IncrementalTextPresenter presenter)
    {
        _presenter = presenter;
        presenter.LayoutUpdated += (_, _) => InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var layout = _presenter.TextLayout;
        var textLength = _presenter.Text?.Length ?? 0;
        if (layout is null || textLength == 0 || _presenter.SearchHighlights.Count == 0) return;
        foreach (var (start, length, brush) in _presenter.SearchHighlights)
        {
            if (length <= 0 || brush is null) continue;
            var from = Math.Clamp(start, 0, textLength);
            var to = Math.Clamp(start + length, from, textLength);
            if (to <= from) continue;
            foreach (var rect in layout.HitTestTextRange(from, to - from))
            {
                context.DrawRectangle(brush, null, rect);
            }
        }
    }
}

internal sealed class ImagePlaceholderSource(
    string text,
    GenericTextRunProperties props,
    Bitmap image,
    int imageStart,
    int imageSyntaxLength,
    double maxWidth) : ITextSource
{
    public TextRun? GetTextRun(int textSourceIndex)
    {
        if (textSourceIndex >= text.Length) return null;

        
        if (textSourceIndex >= imageStart && textSourceIndex < imageStart + 1)
        {
            return new InlineImageDrawableRun(image, maxWidth);
        }
        if (textSourceIndex == imageStart + 1)
        {
            
            var rest = text[(imageStart + 1)..];
            return rest.Length == 0 ? null : new TextCharacters(rest.AsMemory(), props);
        }
        if (textSourceIndex < imageStart)
        {
            var head = text[..imageStart];
            return head.Length == 0 ? null : new TextCharacters(head.AsMemory(), props);
        }
        return null;
    }
}
