using global::Avalonia;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.Media;
using global::Avalonia.Media.Imaging;
using global::Avalonia.Media.TextFormatting;
using global::Avalonia.Utilities;
using global::Avalonia.VisualTree;
using System.Buffers;
using System.Collections.Concurrent;
using System.Text;
using CodeWF.Avalonia.Markdown.MathRendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

internal sealed class MarkdownInlinePresenter(MarkdownBlockViewOptions options, bool plain) : TextPresenter
{
    private double _availableWidth = double.PositiveInfinity;
    protected override Size MeasureOverride(Size availableSize)
    { _availableWidth = availableSize.Width; return base.MeasureOverride(availableSize); }
    protected override Size ArrangeOverride(Size finalSize)
    { _availableWidth = finalSize.Width; return base.ArrangeOverride(finalSize); }

        private readonly List<ImageOverlay> _imageOverlays = [];
        private readonly List<MathOverlay> _mathOverlays = [];
    private TextLayout? _lastLayout;
        private List<MarkdownTextRun>? _cachedRuns;
    private string? _cachedRunsSource;
    private MarkdownSyntaxOptions? _cachedRunsOptions;

        private readonly TextRunCache _runCache = new();
    private string? _cachedLayoutText;
    private int[]? _cachedLineStarts = [];
    private string? _cachedShapingSignature;
    private string? _cachedOverlaySignature;

    private sealed record ImageOverlay(int Start, Bitmap? Bitmap, double Width, double Height);

    private sealed record MathOverlay(int Start, string Latex);

    private static readonly ConcurrentDictionary<string, Bitmap?> ImageBank = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, MarkdownMathPainter> MathPainters = new(StringComparer.Ordinal);

        private sealed record RemoteImageEntry(Bitmap? Bitmap, DateTime AttemptedAt, bool Failed);

    private static readonly ConcurrentDictionary<string, RemoteImageEntry> RemoteImageBank = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, byte> RemoteImageInFlight = new(StringComparer.Ordinal);
        private static readonly TimeSpan RemoteImageRetryWindow = TimeSpan.FromSeconds(30);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        
        if ((_imageOverlays.Count > 0 || _mathOverlays.Count > 0)
            && change.Property.Name is "CaretIndex" or "SelectionStart" or "SelectionEnd")
            InvalidateTextLayout();
    }

    private Bitmap? LoadImage(string url)
    {
        var path = ResolveImagePath(url, options.ImageBasePath);
        if (path is not null) return ImageBank.GetOrAdd(path, Decode);

        
        
        
        if (!Uri.TryCreate(url, UriKind.Absolute, out var remote) || remote.Scheme is not ("http" or "https")) return null;
        var key = remote.ToString();
        if (RemoteImageBank.TryGetValue(key, out var entry))
        {
            if (entry.Bitmap is { } ready) return ready;
            if (!entry.Failed || DateTime.UtcNow - entry.AttemptedAt < RemoteImageRetryWindow) return null;
        }
        if (!RemoteImageInFlight.TryAdd(key, 0)) return null;
        RemoteImageBank[key] = new RemoteImageEntry(null, DateTime.UtcNow, Failed: false);
        _ = LoadRemoteImageAsync(key, url, remote.Host);
        return null;
        static Bitmap? Decode(string p)
        {
            try
            {
                if (!File.Exists(p)) return null;
                if (LooksLikeSvg(p))
                {
                    
                    
                    using var png = new MemoryStream(MarkdownSvgRasterizer.RenderToPngBytes(File.ReadAllBytes(p)));
                    return Bitmap.DecodeToWidth(png, 640);
                }
                using var stream = File.OpenRead(p);
                return Bitmap.DecodeToWidth(stream, 640);
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownInlinePresenter] {ex}", ex);
                return null;
            }
        }

        
        static bool LooksLikeSvg(string p)
        {
            if (string.Equals(Path.GetExtension(p), ".svg", StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                using var stream = File.OpenRead(p);
                Span<byte> prefix = stackalloc byte[64];
                var read = stream.Read(prefix);
                var head = Encoding.UTF8.GetString(prefix[..read]).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
                return head.StartsWith("<svg", StringComparison.OrdinalIgnoreCase)
                       || head.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) && head.Contains("<svg", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownInlinePresenter] {ex}", ex);
                return false;
            }
        }
    }

    private async Task LoadRemoteImageAsync(string key, string url, string host)
    {
        Bitmap? bitmap = null;
        var failed = false;
        try
        {
            var source = await MarkdownImageSourceLoader.LoadAsync(url, options.ImageBasePath);
            if (source.IsSvg && source.Bytes.Length > 0)
            {
                
                var png = MarkdownSvgRasterizer.RenderToPngBytes(source.Bytes);
                using var svgStream = new MemoryStream(png);
                bitmap = new Bitmap(svgStream);
            }
            else if (source.Bytes.Length > 0)
            {
                using var stream = new MemoryStream(source.Bytes);
                bitmap = new Bitmap(stream); 
            }
            failed = bitmap is null;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownInlinePresenter] {ex}", ex);
            failed = true;
        }
        finally
        {
            RemoteImageInFlight.TryRemove(key, out _);
            RemoteImageBank[key] = new RemoteImageEntry(bitmap, DateTime.UtcNow, failed);
            global::Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateTextLayout, global::Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    private static string? ResolveImagePath(string url, string? basePath)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return uri.Scheme == "file" ? uri.LocalPath : null; 
        if (Path.IsPathRooted(url)) return url;
        if (string.IsNullOrEmpty(basePath)) return null;
        
        var baseDir = File.Exists(basePath) ? Path.GetDirectoryName(basePath) : basePath;
        return string.IsNullOrEmpty(baseDir) ? null : Path.GetFullPath(Path.Combine(baseDir, url));
    }

    protected override TextLayout CreateTextLayout()
    {
        if (plain) return base.CreateTextLayout();
        var source = Text ?? "";
        var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        _imageOverlays.Clear();
        _mathOverlays.Clear();
        
        
        if (!ReferenceEquals(_cachedRunsSource, source) || !Equals(_cachedRunsOptions, options.SyntaxOptions))
        {
            _cachedRuns = MarkdownTextRunParser.Parse(source, options.SyntaxOptions);
            _cachedRunsSource = source;
            _cachedRunsOptions = options.SyntaxOptions;
        }
        var runs = _cachedRuns!;
        var styles = new List<ValueSpan<TextRunProperties>>();
        string text;
        
        
        var display = ArrayPool<char>.Shared.Rent(Math.Max(1, source.Length));
        try
        {
            display.AsSpan(0, source.Length).Fill('\u200b');
            var cursor = 0;
            foreach (var run in runs)
            {
                var start = Math.Clamp(run.SourceStart, cursor, source.Length);
                if (start > cursor) Hide(cursor, start - cursor);
                if ((run.ImageUrl is not null || run.MathLatex is not null) && run.SourceLength > 0)
                {
                    
                    var spanLength = Math.Min(run.SourceLength, source.Length - start);
                    var em = FontSize * 2;
                    var revealed = SelectionStart != SelectionEnd
                        ? start < SelectionEnd && SelectionStart < start + spanLength
                        : CaretIndex > start && CaretIndex < start + spanLength;
                    if (revealed)
                    {
                        source.AsSpan(start, spanLength).CopyTo(display.AsSpan(start));
                        styles.Add(new(start, spanLength,
                            new GenericTextRunProperties(face, FontSize, foregroundBrush: Foreground)));
                    }
                    else
                    {
                        if (run.ImageUrl is not null)
                        {
                            var imageBitmap = LoadImage(run.ImageUrl);
                            if (imageBitmap is null)
                            {
                                
                                
                                source.AsSpan(start, spanLength).CopyTo(display.AsSpan(start));
                                styles.Add(new(start, spanLength,
                                    new GenericTextRunProperties(face, FontSize, foregroundBrush: Foreground)));
                                cursor = start + spanLength;
                                continue;
                            }
                            var (width, height) = ImageDrawSize(imageBitmap);
                            _imageOverlays.Add(new ImageOverlay(start, imageBitmap, width, height));
                            em = Math.Min(height, FontSize * 2);
                        }
                        else
                        {
                            _mathOverlays.Add(new MathOverlay(start, run.MathLatex!));
                        }
                        
                        
                        display.AsSpan(start, spanLength).Fill(' ');
                        styles.Add(new(start, spanLength, new GenericTextRunProperties(face,
                            em, foregroundBrush: Brushes.Transparent)));
                    }
                    cursor = start + spanLength;
                    continue;
                }
                var length = Math.Min(run.Text.Length, source.Length - start);
                if (length > 0)
                {
                    run.Text.AsSpan(0, length).CopyTo(display.AsSpan(start));
                    var typeface = new Typeface(run.Code ? options.CodeFontFamily : FontFamily,
                        run.Italic ? FontStyle.Italic : FontStyle, run.Bold ? FontWeight.Bold : FontWeight, FontStretch);
                    var decoration = run.Strike ? TextDecorations.Strikethrough : run.LinkUrl is not null ? TextDecorations.Underline : null;
                    
                    var themeTextColor = (Foreground as SolidColorBrush)?.Color ?? Colors.Black;
                    var spanBackgroundColor = MarkdownSpanStyle.TryGetColor(run.Background);
                    var foreground = run.Code ? options.CodeBrush
                        : MarkdownSpanStyle.EnsureReadable(
                              MarkdownSpanStyle.TryGetColor(run.Foreground),
                              spanBackgroundColor,
                              themeTextColor) is { } readable
                            ? new SolidColorBrush(readable)
                            : (run.LinkUrl is not null ? options.LinkBrush : Foreground);
                    var background = run.Code ? options.CodeBackgroundBrush
                        : spanBackgroundColor is { } backgroundColor ? new SolidColorBrush(backgroundColor) : null;
                    styles.Add(new(start, length, new GenericTextRunProperties(typeface, run.FontSize ?? FontSize, decoration,
                        foreground, background)));
                }
                cursor = start + length;
            }
            if (cursor < source.Length) Hide(cursor, source.Length - cursor);
            
            text = source.Length == 0 ? string.Empty : new string(display, 0, source.Length);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(display);
        }
        if (text.Length == 0)
        {
            
            
            
            text = " ";
            styles.Add(new(0, 1, new GenericTextRunProperties(face, FontSize, foregroundBrush: Brushes.Transparent)));
        }
        var compositionStart = Math.Clamp(CaretIndex, 0, source.Length);
        var compositionLength = PreeditText?.Length ?? 0;
        if (compositionLength > 0)
        {
            
            var inherited = styles.FirstOrDefault(s => s.Start <= compositionStart && s.Start + s.Length > compositionStart && s.Value.FontRenderingEmSize > .01).Value
                ?? styles.LastOrDefault(s => s.Start < compositionStart && s.Value.FontRenderingEmSize > .01).Value
                ?? new GenericTextRunProperties(face, FontSize, foregroundBrush: Foreground);
            var shifted = new List<ValueSpan<TextRunProperties>>();
            foreach (var span in styles)
            {
                var end = span.Start + span.Length;
                if (end <= compositionStart) shifted.Add(span);
                else if (span.Start >= compositionStart) shifted.Add(new(span.Start + compositionLength, span.Length, span.Value));
                else
                {
                    shifted.Add(new(span.Start, compositionStart - span.Start, span.Value));
                    shifted.Add(new(compositionStart + compositionLength, end - compositionStart, span.Value));
                }
            }
            shifted.Add(new(compositionStart, compositionLength, inherited));
            styles = shifted.OrderBy(s => s.Start).ToList();
            text = text.Insert(compositionStart, PreeditText!);
        }
        var selectionStart = Math.Min(SelectionStart, SelectionEnd);
        var selectionEnd = Math.Max(SelectionStart, SelectionEnd);
        List<ValueSpan<TextRunProperties>> overrides;
        if (selectionStart == selectionEnd && compositionLength == 0)
        {
            
            
            overrides = styles;
        }
        else
        {
            overrides = new List<ValueSpan<TextRunProperties>>();
            foreach (var span in styles)
            {
                var end = span.Start + span.Length;
                var boundaries = new[] { span.Start, end, selectionStart, selectionEnd, compositionStart, compositionStart + compositionLength }
                    .Where(index => index >= span.Start && index <= end).Distinct().Order().ToArray();
                for (var i = 0; i + 1 < boundaries.Length; i++)
                {
                    var start = boundaries[i]; var finish = boundaries[i + 1]; var properties = span.Value;
                    var composing = compositionLength > 0 && start >= compositionStart && finish <= compositionStart + compositionLength;
                    var selected = start >= selectionStart && finish <= selectionEnd && selectionStart != selectionEnd;
                    if ((selected && SelectionForegroundBrush is not null || composing) && properties.FontRenderingEmSize > .01)
                        properties = new GenericTextRunProperties(properties.Typeface, properties.FontRenderingEmSize,
                            composing ? TextDecorations.Underline : properties.TextDecorations,
                            selected ? SelectionForegroundBrush : properties.ForegroundBrush,
                            selected && SelectionForegroundBrush is not null ? null : properties.BackgroundBrush,
                            properties.BaselineAlignment, properties.CultureInfo, properties.FontFeatures);
                    overrides.Add(new(start, finish - start, properties));
                }
            }
        }
        var mixedSizes = styles.Any(span => span.Value.FontRenderingEmSize > FontSize + .01);
        var layoutFontSize = mixedSizes ? MarkdownLineMetrics.StrutFontSize(face, FontSize, LineHeight) : FontSize;
        ApplyShapedCacheInvalidation(text);
        var layout = new TextLayout(text, face, layoutFontSize, Foreground, TextAlignment, TextWrapping,
            maxWidth: _availableWidth > 0 ? _availableWidth : double.PositiveInfinity,
            flowDirection: FlowDirection, fontFeatures: FontFeatures,
            lineHeight: mixedSizes ? double.NaN : LineHeight, letterSpacing: LetterSpacing, textStyleOverrides: overrides,
            textRunCache: _runCache);
        _lastLayout = layout;
        _cachedLineStarts = layout.TextLines.Select(line => line.FirstTextSourceIndex).ToArray();
        return layout;

                void ApplyShapedCacheInvalidation(string text)
        {
            var shapingSignature = $"{FontFamily};{FontStyle};{FontWeight};{FontStretch};{FontSize};{LetterSpacing};{FontFeatures?.Count ?? 0};{options.CodeFontFamily}";
            var overlaySignature = _imageOverlays.Count == 0 ? string.Empty
                : string.Join(';', _imageOverlays.Select(o => $"{o.Start}:{Math.Round(o.Width * 8)}"));
            if (_cachedShapingSignature != shapingSignature || _cachedOverlaySignature != overlaySignature)
            {
                _runCache.Invalidate();
            }
            else if (_cachedLayoutText is { } previous)
            {
                var common = 0;
                var limit = Math.Min(previous.Length, text.Length);
                while (common < limit && previous[common] == text[common]) common++;
                var lineStart = 0;
                if (_cachedLineStarts is { } starts)
                {
                    foreach (var start in starts)
                    {
                        if (start > common) break;
                        lineStart = start;
                    }
                }
                _runCache.InvalidateFrom(lineStart);
            }
            _cachedLayoutText = text;
            _cachedShapingSignature = shapingSignature;
            _cachedOverlaySignature = overlaySignature;
        }
        void Hide(int start, int length) => styles.Add(new(start, length,
            new GenericTextRunProperties(face, .001, foregroundBrush: Brushes.Transparent)));
    }

        private (double Width, double Height) ImageDrawSize(Bitmap? bitmap)
    {
        if (bitmap is null) return (0, 0);
        var maxWidth = Math.Max(80, _availableWidth - 32);
        var height = Math.Min(bitmap.PixelSize.Height, FontSize * 2);
        var width = bitmap.PixelSize.Width * height / bitmap.PixelSize.Height;
        if (width > maxWidth)
        {
            width = maxWidth;
            height = bitmap.PixelSize.Height * width / bitmap.PixelSize.Width;
        }
        return (width, height);
    }

        internal void DrawImageOverlays(DrawingContext context, Visual coordinateSpace)
    {
        if ((_imageOverlays.Count == 0 && _mathOverlays.Count == 0) || _lastLayout is null) return;
        var offset = this.TranslatePoint(default, coordinateSpace);
        foreach (var overlay in _imageOverlays)
        {
            if (overlay.Bitmap is null) continue;
            var origin = _lastLayout.HitTestTextPosition(overlay.Start);
            var top = origin.Y + Math.Max(0, (origin.Height - overlay.Height) / 2);
            var pos = offset is { } o ? new Point(origin.X + o.X, top + o.Y) : new Point(origin.X, top);
            context.DrawImage(overlay.Bitmap, new Rect(pos, new Size(overlay.Width, overlay.Height)));
        }

        if (_mathOverlays.Count == 0) return;
        var foreground = (Foreground as SolidColorBrush)?.Color ?? Colors.Black;
        foreach (var overlay in _mathOverlays)
        {
            var painter = MathPainters.GetOrAdd(overlay.Latex, latex => new MarkdownMathPainter
            {
                LaTeX = latex,
                DisplayErrorInline = false
            });
            painter.FontSize = (float)FontSize;
            painter.TextColor = foreground;
            painter.ErrorColor = foreground;
            var bounds = painter.Measure();
            var size = new Size(Math.Max(1, bounds.Width), Math.Max(1, bounds.Height));
            var origin = _lastLayout.HitTestTextPosition(overlay.Start);
            var top = origin.Y + Math.Max(0, (origin.Height - size.Height) / 2);
            var pos = offset is { } o ? new Point(origin.X + o.X, top + o.Y) : new Point(origin.X, top);
            using var translated = context.PushTransform(Matrix.CreateTranslation(pos));
            var canvas = new AvaloniaMathCanvas(context, size);
            painter.Draw(canvas, CSharpMath.Rendering.FrontEnd.TextAlignment.Left);
        }
    }
}
