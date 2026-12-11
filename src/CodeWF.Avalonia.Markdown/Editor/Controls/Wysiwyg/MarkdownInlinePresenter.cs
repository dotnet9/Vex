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

/// <summary>保留 TextBox 的输入法、选择和光标；显示行内样式并保持源码字符索引。
/// 行内图片：源码区间以零宽占位+撑行高样式维持索引契约，图片按版面几何叠绘；
/// 光标/选区进入语法区间时显源码（muya 行为）。</summary>
internal sealed class MarkdownInlinePresenter(MarkdownBlockViewOptions options, bool plain) : TextPresenter
{
    private double _availableWidth = double.PositiveInfinity;
    protected override Size MeasureOverride(Size availableSize)
    { _availableWidth = availableSize.Width; return base.MeasureOverride(availableSize); }
    protected override Size ArrangeOverride(Size finalSize)
    { _availableWidth = finalSize.Width; return base.ArrangeOverride(finalSize); }

    /// <summary>当前版面的图片叠绘清单（CreateTextLayout 重建时刷新）。</summary>
    private readonly List<ImageOverlay> _imageOverlays = [];
    /// <summary>当前版面的行内数学叠绘清单（几何在绘制时按当前版面命中）。</summary>
    private readonly List<MathOverlay> _mathOverlays = [];
    private TextLayout? _lastLayout;
    /// <summary>行内 run 解析缓存：键为源码引用与语法选项（光标/选区驱动的重建直接复用）。</summary>
    private List<MarkdownTextRun>? _cachedRuns;
    private string? _cachedRunsSource;
    private MarkdownSyntaxOptions? _cachedRunsOptions;

    /// <summary>
    /// Shaped 缓冲缓存（Avalonia 12.1+ TextRunCache）：段落末尾追加等场景只重排脏点之后，
    /// 实测 9.7KB 段落追加 13.3 → 4.5 ms/次。失效策略（缺一即错，勿简化）：
    /// ① 全局 shaping 签名（字体/字号/字距/行内码字体）或叠绘几何变化 → 全量失效；
    /// ② 文本变化 → 失效回退到包含脏点的行首（缓存按行起始整行键控，只失效脏点会让
    ///    行内编辑命中陈旧整行缓存）；③ 文本未变（选区/光标驱动的重建）→ 不失效，
    ///    选区前景等颜色覆盖不影响 shaped 缓冲。行首索引来自上次版面 TextLines。
    /// </summary>
    private readonly TextRunCache _runCache = new();
    private string? _cachedLayoutText;
    private int[]? _cachedLineStarts = [];
    private string? _cachedShapingSignature;
    private string? _cachedOverlaySignature;

    private sealed record ImageOverlay(int Start, Bitmap? Bitmap, double Width, double Height);

    private sealed record MathOverlay(int Start, string Latex);

    private static readonly ConcurrentDictionary<string, Bitmap?> ImageBank = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, MarkdownMathPainter> MathPainters = new(StringComparer.Ordinal);

    /// <summary>远程图片（http/https）加载状态：位图就绪或失败冷却。Typora 对齐——编辑态内嵌网络图。</summary>
    private sealed record RemoteImageEntry(Bitmap? Bitmap, DateTime AttemptedAt, bool Failed);

    private static readonly ConcurrentDictionary<string, RemoteImageEntry> RemoteImageBank = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, byte> RemoteImageInFlight = new(StringComparer.Ordinal);
    /// <summary>失败冷却窗：冷却期内不重试，避免断网时每次重排都打一次网络。</summary>
    private static readonly TimeSpan RemoteImageRetryWindow = TimeSpan.FromSeconds(30);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // 嵌入对象区间的显源码/叠绘随光标与选区切换，需要整层重建（纯文本块零开销）。
        if ((_imageOverlays.Count > 0 || _mathOverlays.Count > 0)
            && change.Property.Name is "CaretIndex" or "SelectionStart" or "SelectionEnd")
            InvalidateTextLayout();
    }

    private Bitmap? LoadImage(string url)
    {
        var path = ResolveImagePath(url, options.ImageBasePath);
        if (path is not null) return ImageBank.GetOrAdd(path, Decode);

        // 远程图片：异步经 MarkdownImageSourceLoader（磁盘缓存 + 32MB 上限 + 宿主解析回调）。
        // 首帧未就绪返回 null（调用方回退显源码），就绪后失效版面重排补绘；
        // 失败进入 30s 冷却，避免断网时每次重排都打网络。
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
                    // 本地 SVG 与远程 SVG 同管线（Skia 光栅化）——Avalonia Bitmap 解码器
                    // 不认 SVG，直接喂字节会抛异常恒回退显源码。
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

        // 扩展名之外再看内容前缀（.svg 内容写错扩展名的文档同样命中光栅化管线）。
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
                // SVG 远程图：栅格化为 PNG 后解码（与阅读视图同一栅格化管线）。
                var png = MarkdownSvgRasterizer.RenderToPngBytes(source.Bytes);
                using var svgStream = new MemoryStream(png);
                bitmap = new Bitmap(svgStream);
            }
            else if (source.Bytes.Length > 0)
            {
                using var stream = new MemoryStream(source.Bytes);
                bitmap = new Bitmap(stream); // GIF 取首帧（内嵌叠绘不做动画）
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
            return uri.Scheme == "file" ? uri.LocalPath : null; // http(s) 等远程图暂不内嵌，回退源码显示
        if (Path.IsPathRooted(url)) return url;
        if (string.IsNullOrEmpty(basePath)) return null;
        // 应用契约：basePath 为文档完整路径（相对图片相对其所在目录解析）。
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
        // 解析结果只依赖源码文本：光标/选区驱动的重建（叠绘显源码切换）直接复用，
        // 避免每次重建都重扫整块 Markdown。
        if (!ReferenceEquals(_cachedRunsSource, source) || !Equals(_cachedRunsOptions, options.SyntaxOptions))
        {
            _cachedRuns = MarkdownTextRunParser.Parse(source, options.SyntaxOptions);
            _cachedRunsSource = source;
            _cachedRunsOptions = options.SyntaxOptions;
        }
        var runs = _cachedRuns!;
        var styles = new List<ValueSpan<TextRunProperties>>();
        string text;
        // 隐藏的语法仍占一个源码索引，但不能包含实际换行而影响段落排版。
        // 长段落逐键重建：显示缓冲走池化数组，避免每次整块堆分配。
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
                    // 嵌入对象（行内图片/行内数学）：整个语法区间显源码（光标/选区在内）或占位叠绘。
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
                                // 图片不可得（远程未就绪/加载失败/本地缺失）：回退显示源码——
                                // 透明占位会让正文凭空消失；远程就绪后失效版面重排翻回叠绘。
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
                        // 占位字符用空格而非零宽符：全 em 下零宽符触发字体回退会崩掉整行 shaping
                        //（实测整行文字消失）；空格有真实宽度（预留对象横空间）、无回退、透明不可见。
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
                    // 样式优先级：行内代码 > <span style>（对比度不足回退主题） > 链接 > 默认前景。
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
            // 池化数组可能比源码长，必须按长度切片构造字符串。
            text = source.Length == 0 ? string.Empty : new string(display, 0, source.Length);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(display);
        }
        if (text.Length == 0)
        {
            // 空块光标需要行高支撑：占位/隐藏管线对空源码产出空 TextLayout，
            // HitTestTextPosition(0) 高度为 0，光标画出即不可见（真机"没有光标"根因）。
            // 布局层填一个透明空格，仅撑行高；源码索引契约不动（TextBox.Text 仍为空）。
            text = " ";
            styles.Add(new(0, 1, new GenericTextRunProperties(face, FontSize, foregroundBrush: Brushes.Transparent)));
        }
        var compositionStart = Math.Clamp(CaretIndex, 0, source.Length);
        var compositionLength = PreeditText?.Length ?? 0;
        if (compositionLength > 0)
        {
            // 预编辑沿用光标处的富文本样式，不重新解析未提交的 Markdown。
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
            // 常态打字（无选区、无组合输入）没有任何跨度切分可做：样式即最终覆盖，
            // 跳过逐 span 的边界数组分派（原本每个 span 都要分配数组再走一遍）。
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

        /// <summary> shaped 缓存失效决策：见 _runCache 字段注释。text 为含组合插入的最终显示文本。</summary>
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

    /// <summary>显示尺寸：高 2×正文行字号封顶（更高会毒化整行版面，实测文字消失）、宽随可用宽收，保纵横比。</summary>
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

    /// <summary>叠绘嵌入对象（行内图片 + 行内数学；宿主 TextBox 渲染层调用，presenter 自身 Render 密封）。
    /// 几何来自当前 TextLayout 命中测试，坐标映射到 coordinateSpace。</summary>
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
