using AnimatedImage.Avalonia;
using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Controls.Metadata;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.Media.Imaging;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;
using CodeWF.Toolkit.Lang;
using SkiaSharp;

using CodeWF.Avalonia.Markdown.Mermaid;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

/// <summary>正文图片的尺寸策略；默认保留原有自然尺寸与最大尺寸约束。</summary>
public enum MarkdownImageSizing
{
    Natural,
    FillAvailableWidth
}

[TemplatePart(ContentHostPartName, typeof(ContentControl), IsRequired = true)]
[TemplatePart(SourceInputPartName, typeof(TextBox))]
public class MarkdownImage : TemplatedControl, CodeWF.Avalonia.Markdown.Rendering.IMarkdownInteractiveVisual
{
    private const string ContentHostPartName = "PART_ContentHost";
    private const string SourceInputPartName = "PART_SourceInput";
    private const double DefaultMaxImageWidth = 900;
    private const double DefaultMaxImageHeight = 520;
    private const long MaxImageByteCacheBytes = 128L * 1024 * 1024;
    private const long MaxImagePreviewCacheBytes = 64L * 1024 * 1024;

    private static readonly Dictionary<string, MarkdownImageSource> ImageByteCache = new(StringComparer.Ordinal);
    private static readonly LinkedList<string> ImageByteCacheOrder = new();
    private static readonly object ImageByteCacheGate = new();
    private static long _imageByteCacheBytes;

    private static readonly Dictionary<string, byte[]> ImagePreviewCache = new(StringComparer.Ordinal);
    private static readonly LinkedList<string> ImagePreviewCacheOrder = new();
    private static readonly object ImagePreviewCacheGate = new();
    private static long _imagePreviewCacheBytes;
    private static long _imageCacheGeneration;

    // ---- 失败负缓存：加载失败（404/断网/损坏文件）在 TTL 内不再发起加载 ----
    // 否则虚拟化每次重物化、重新渲染都从头打网络/磁盘，长文档滚动被失败请求反复拖慢。
    // 参照 TKCode.Arc 图片管线失败地址负缓存与仓内先例（MarkdownInlinePresenter 30s 冷却窗）。
    private const long DefaultFailedLoadTtlMilliseconds = 30_000;
    private static readonly Dictionary<string, long> FailedLoadMilliseconds = new(StringComparer.Ordinal);
    private static readonly object FailedLoadGate = new();

    /// <summary>测试钩子：负缓存时钟（默认环境启动毫秒）。</summary>
    internal static Func<long> FailedLoadClock { get; set; } = static () => Environment.TickCount64;

    /// <summary>测试钩子：负缓存 TTL（毫秒）。</summary>
    internal static long FailedLoadTtlMilliseconds { get; set; } = DefaultFailedLoadTtlMilliseconds;

    internal static int FailedLoadCount
    {
        get
        {
            lock (FailedLoadGate) return FailedLoadMilliseconds.Count;
        }
    }

    internal static bool IsNegativeCached(string cacheKey)
    {
        var now = FailedLoadClock();
        lock (FailedLoadGate)
        {
            if (!FailedLoadMilliseconds.TryGetValue(cacheKey, out var failedAt))
            {
                return false;
            }

            if (now - failedAt < FailedLoadTtlMilliseconds)
            {
                return true;
            }

            // 过期：顺手移除，避免长期运行下字典被失败地址撑大。
            FailedLoadMilliseconds.Remove(cacheKey);
            return false;
        }
    }

    internal static void MarkLoadFailed(string cacheKey)
    {
        lock (FailedLoadGate)
        {
            FailedLoadMilliseconds[cacheKey] = FailedLoadClock();
        }
    }

    internal static void MarkLoadSucceeded(string cacheKey)
    {
        lock (FailedLoadGate)
        {
            FailedLoadMilliseconds.Remove(cacheKey);
        }
    }

    internal static int? SelectDecodeTargetWidth(Size? knownPixelSize, double lastMeasuredContentWidth, double renderScaling)
    {
        double? displayWidth = knownPixelSize is { Width: > 0 } size
            ? Math.Max(CalculateDisplaySizeFor(size).Width, lastMeasuredContentWidth)
            : null;
        return MarkdownImageDecodePolicy.SelectTargetWidth(
            knownPixelSize is { Width: > 0 } pixels ? (int)pixels.Width : null,
            displayWidth,
            renderScaling);
    }

    /// <summary>与实例 <see cref="CalculateDisplaySize"/> 同规则的纯函数版（默认上限口径）。</summary>
    private static (double Width, double Height) CalculateDisplaySizeFor(Size pixelSize)
    {
        var maxWidth = DefaultMaxImageWidth;
        var maxHeight = DefaultMaxImageHeight;
        var maxScale = Math.Min(1, Math.Min(maxWidth / Math.Max(1, pixelSize.Width), maxHeight / Math.Max(1, pixelSize.Height)));
        return (Math.Max(1, pixelSize.Width) * maxScale, Math.Max(1, pixelSize.Height) * maxScale);
    }

    internal readonly record struct PreparedMarkdownImage(Bitmap Bitmap, byte[] PreviewBytes, int FrameCount);
    private readonly record struct LoadedMarkdownImage(MarkdownImageSource Source, string CacheKey);

    internal static long CacheGeneration => Volatile.Read(ref _imageCacheGeneration);

    internal static int ImageByteCacheCount
    {
        get
        {
            lock (ImageByteCacheGate) return ImageByteCache.Count;
        }
    }

    internal static int ImagePreviewCacheCount
    {
        get
        {
            lock (ImagePreviewCacheGate) return ImagePreviewCache.Count;
        }
    }

    private ContentControl? _contentHost;
    private TextBox? _sourceInput;
    private Bitmap? _bitmap;
    private MemoryStream? _animatedStream;
    private byte[]? _imageBytes;
    private byte[]? _previewBytes;
    private string? _fileName;
    private bool _isSvg;
    private bool _isGif;
    private bool _isAnimated;
    private long _loadVersion;
    private CancellationTokenSource? _loadCts;
    /// <summary>当前 Source 的加载是否已完成过（成功或失败占位）。行内场景 attach 重试
    /// 只针对「从未完成」：完成过的控件依赖 detach 保留的内容复用，重载会引发闪烁循环。</summary>
    private bool _hasCompletedLoad;
    private string? _completedSource;
    /// <summary>行内宿主缓存（附着时判定）：null=尚未附着，量测按 natural 兜底。</summary>
    private bool? _inlineHosted;
    /// <summary>行高自愈尝试次数（3 次总闸，防 stale 场景无限重试）。</summary>
    private int _rehostAttempts;
    private Point? _pressedPoint;
    private bool _isPointerDragging;
    private Size _imagePixelSize;

    /// <summary>上次量测得到的内容宽（FillAvailableWidth 下=可用宽），作为分桶解码的显示宽线索。</summary>
    private double _lastMeasuredContentWidth;

    // ---- 图上方源码编辑（Typora 式，仅编辑态 MarkdownViewer 的独立成段图片） ----
    private readonly DispatcherTimer _sourcePreviewTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly List<IDisposable> _sourceBindings = [];
    private bool _sourceEditing;
    private bool _sourcePreviewPending;
    private MarkdownViewer? _sourceViewer;
    private TopLevel? _sourceTopLevel;
    private MarkdownImageEditSpan? _sourceSpan;
    private string? _editMarkdown;
    private string? _editSyntax;
    private string? _editSource;
    private string? _editAlt;

    public static readonly StyledProperty<MarkdownImageSizing> SizingProperty =
        AvaloniaProperty.Register<MarkdownImage, MarkdownImageSizing>(nameof(Sizing));

    public MarkdownImageSizing Sizing
    {
        get => GetValue(SizingProperty);
        set => SetValue(SizingProperty, value);
    }

    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<MarkdownImage, string?>(nameof(Source));

    public static readonly StyledProperty<string?> AltTextProperty =
        AvaloniaProperty.Register<MarkdownImage, string?>(nameof(AltText));

    public static readonly StyledProperty<string?> ImageBasePathProperty =
        AvaloniaProperty.Register<MarkdownImage, string?>(nameof(ImageBasePath));

    /// <summary>
    /// 图片源解析回调：对 http(s) 源在远程获取前调用，返回本地文件路径即离线加载
    /// （仍走白名单与大小限制），返回 null 按原样远程获取。典型用途：CDN URL
    /// 反向映射本地文件离线显示。
    /// </summary>
    public static readonly StyledProperty<Func<string, string?>?> ImageSourceResolverProperty =
        AvaloniaProperty.Register<MarkdownImage, Func<string, string?>?>(nameof(ImageSourceResolver));

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public string? AltText
    {
        get => GetValue(AltTextProperty);
        set => SetValue(AltTextProperty, value);
    }

    public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

    public Func<string, string?>? ImageSourceResolver
    {
        get => GetValue(ImageSourceResolverProperty);
        set => SetValue(ImageSourceResolverProperty, value);
    }

    /// <summary>
    /// 图片内容就绪（加载成功/失败占位）后触发。
    /// </summary>
    public event EventHandler? ContentLoaded;

    /// <summary>内容就绪通知：标记完成态，广播事件，再做行内自愈（见 TryRehostIntoTextHost）。</summary>
    private void InvokeContentLoaded()
    {
        _hasCompletedLoad = true;
        _completedSource = Source?.Trim();
        ContentLoaded?.Invoke(this, EventArgs.Empty);
        if (this.IsAttachedToVisualTree())
        {
            Dispatcher.UIThread.Post(TryRehostIntoTextHost, DispatcherPriority.Background);
        }
        else
        {
            AttachedToVisualTree += OnAttachedForRehost;
        }
    }

    private void OnAttachedForRehost(object? sender, VisualTreeAttachmentEventArgs e)
    {
        AttachedToVisualTree -= OnAttachedForRehost;
        Dispatcher.UIThread.Post(TryRehostIntoTextHost, DispatcherPriority.Background);
    }

    /// <summary>
    /// 行内图片自愈：段内行内图片的行高是 TextLayout 排版快照，而 TextBlock 的量测
    /// 短路条件（嵌入控件 IsMeasureValid 且宽度未变）会让异步加载完成后的尺寸变化
    /// 永远不被看见——图片绘制溢出行框、行高保持旧值。此处先自失效再失效宿主
    /// TextBlock：宿主量测时官方的 MeasureEmbeddedControls 会看到 Child 尺寸变化
    /// （resized）并丢弃 TextLayout 重建，行高随之跟上真实图片尺寸。独立成段是块级
    /// 布局（每帧强制重测），找不到宿主即跳过。stale 检查（行框已容纳图片则跳过）
    /// 是防循环关键：虚拟化每次重挂都会走到这里，无检查会形成 Post→布局→attach→Post
    /// 的派发死循环（RunJobs 永不返回，2026-12-02 headless 实锤）。
    /// </summary>
    private void TryRehostIntoTextHost()
    {
        var host = this.GetVisualAncestors().OfType<SelectableTextBlock>().FirstOrDefault();
        if (host is null || host.Bounds.Height >= DesiredSize.Height) return;
        // 3 次总闸：stale 但修复手段失效时不能无限重试（attach 补发场景下会形成风暴）。
        if (++_rehostAttempts > 3) return;
        // 行框是 TextLayout 排版快照：宿主只在「嵌入控件尺寸变化（resized）」时重建，
        // 纯 InvalidateMeasure 对恒定尺寸永远无效。微抖内容 Image 宽 0.5px 强制一次
        // resized，让行框跟上真实图片高度；视觉不可感知。
        if (_contentHost?.Content is Image jitter && _imagePixelSize.Width > 0)
        {
            jitter.Width += 0.5;
        }
        InvalidateMeasure();
        host.InvalidateMeasure();
    }

    static MarkdownImage()
    {
        AffectsMeasure<MarkdownImage>(SizingProperty);
        SourceProperty.Changed.AddClassHandler<MarkdownImage>((image, _) => image.QueueLoad());
        ImageBasePathProperty.Changed.AddClassHandler<MarkdownImage>((image, _) => image.QueueLoad());
        ImageSourceResolverProperty.Changed.AddClassHandler<MarkdownImage>((image, _) => image.QueueLoad());
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RegisterLiveImage(this);
        // 行内宿主判定必须在附着时做并缓存：首次量测发生在附着前（祖先链不可见，
        // 判空走 fill），附着后判真走 natural——两态随窗口化物化翻转=宽度反馈振荡
        // （2026-12-02 headless 实锤，MarkdownImage 376↔386 无限重排）。未附着期间
        // 用 natural 兜底（尺寸恒定，块级 fill 在附着后第一帧跟上）。
        _inlineHosted = this.GetVisualAncestors().OfType<SelectableTextBlock>().Any();
        // 行内图片（InlineUIContainer）的排版尺寸是 TextLayout 的一次性快照且之后无布局
        // 活动重测——模板应用挂在首次量测上，而首次量测因快照恒 0 永不发生，PART_ContentHost
        // 拿不到、加载链路全死（0×0 死锁的根）。附着即手动应用模板，断掉这层依赖。
        ApplyTemplate();
        // 在途加载不因 detach 作废（见 OnDetachedFromVisualTree）：结果送达时照常
        // SetContent，重挂即显示，无需 attach 重试（重试在虚拟化边界会无限循环）。
        // 行高自愈补发：内容就绪通知（InvokeContentLoaded 的 Post）可能被随后的 detach
        // 抢时序空转（离树找不到宿主）。attach 时对「行框仍矮于图片」的实例补发一次——
        // TryRehostIntoTextHost 的 stale 检查保证已收敛行框空转，不触发失效链，
        // 不会重现无门禁时代（2026-12-02）的 attach→失效→attach 布局风暴。
        if (_hasCompletedLoad && _bitmap is not null)
        {
            Dispatcher.UIThread.Post(TryRehostIntoTextHost, DispatcherPriority.Background);
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _contentHost = e.NameScope.Find<ContentControl>(ContentHostPartName);
        _sourceInput = e.NameScope.Find<TextBox>(SourceInputPartName);
        if (_sourceInput is { } sourceInput)
        {
            sourceInput.KeyDown += OnSourceInputKeyDown;
            sourceInput.LostFocus += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_sourceEditing && sourceInput.IsKeyboardFocusWithin != true) CommitSourceEdit();
            });
            sourceInput.TextChanged += (_, _) =>
            {
                if (!_sourceEditing) return;
                _sourcePreviewTimer.Stop();
                _sourcePreviewPending = true;
                _sourcePreviewTimer.Start();
            };
            _sourcePreviewTimer.Tick += (_, _) =>
            {
                _sourcePreviewTimer.Stop();
                if (_sourceEditing && _sourcePreviewPending)
                {
                    _sourcePreviewPending = false;
                    ApplySourcePreview();
                }
            };
        }

        QueueLoad();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnregisterLiveImage(this);
        // 块被重渲染/虚拟化回收前先提交未落盘的源码，避免用户输入丢失（与 MermaidDiagramView 一致）。
        CommitSourceEdit();
        // 不作废在途加载、不清已加载内容：detach（窗口摘挂/宿主 Inlines 重建）只是暂时
        // 离树，在途结果到达时照常 SetContent（挂载与否不影响内容状态），重挂即显示。
        // 此前 detach 取消+作废在途加载导致「结果被丢弃且无人重启」，逼出过 attach 重试，
        // 而重试在虚拟化边界形成无限循环（闪烁/布局死循环，2026-12-02 双实锤）。
        // 位图生命周期随实例 GC 与静态预览缓存（ImagePreviewCache）管理。
        base.OnDetachedFromVisualTree(e);
    }

    private void QueueLoad()
    {
        var source = Source?.Trim();
        var version = Interlocked.Increment(ref _loadVersion);
        CancelCurrentLoad();
        _rehostAttempts = 0;

        if (string.IsNullOrWhiteSpace(source))
        {
            TrimImageState();
            SetContent(null);
            return;
        }

        var loadCts = new CancellationTokenSource();
        _loadCts = loadCts;
        _ = LoadAsync(source, version, loadCts);
    }

    private void CancelCurrentLoad()
    {
        var loadCts = _loadCts;
        _loadCts = null;
        loadCts?.Cancel();
    }

    private void ClearImageState()
    {
        var oldBitmap = _bitmap;
        var oldAnimatedStream = _animatedStream;
        _bitmap = null;
        _animatedStream = null;
        _imageBytes = null;
        _previewBytes = null;
        _fileName = null;
        _isSvg = false;
        _isGif = false;
        _isAnimated = false;
        _pressedPoint = null;
        _isPointerDragging = false;

        SetContent(null);
        oldBitmap?.Dispose();
        oldAnimatedStream?.Dispose();
    }

    /// <summary>
    /// 解码结果只保留在静态缓存里；控件被回收/重建时 <see cref="ClearImageState"/> 不应丢弃它，
    /// 否则块重新物化又要从字节重新解码（SVG/GIF 还要重新光栅化），滚动就卡。
    /// </summary>
    private void TrimImageState()
    {
        _bitmap = null;
        _imageBytes = null;
        _fileName = null;
        _pressedPoint = null;
        _isPointerDragging = false;
    }

    private async Task LoadAsync(string source, long version, CancellationTokenSource loadCts)
    {
        var token = loadCts.Token;
        var imageBasePath = ImageBasePath;
        var resolvedPath = TryResolveLocalSource(source);
        var cacheGeneration = Volatile.Read(ref _imageCacheGeneration);
        var cacheKey = MarkdownImageSourceLoader.CreateCacheKey(source, imageBasePath, resolvedPath is not null
            ? _ => resolvedPath
            : null);

        // 像素尺寸缓存命中：控件重建（块解体/重物化）时同步恢复真实宽高，
        // 首轮量测即为正确高度——否则 0 高起步、异步解码后跳变，extent 反复修正
        // 引发锚点补偿风暴（滚轮冻结/滚动条脱节）。
        if (TryGetImageDimensions(cacheKey, out var knownSize))
        {
            _imagePixelSize = knownSize;
            SetContent(CreateSizedImageHolder(knownSize));
        }

        // 失败负缓存命中：TTL 内不再发起加载（虚拟化重物化不重复打网络），直接展示失败占位。
        if (IsNegativeCached(cacheKey))
        {
            await ShowFallbackAsync(
                version,
                string.Format(MarkdownLocalization.GetResource(CodeWF.Avalonia.Markdown.MarkdownL.ImageLoadFailed), AltText ?? source));
            return;
        }

        // 分桶解码目标：尺寸缓存已知原图宽时按「估算显示宽 × 渲染缩放」取桶，只降不升；
        // 首看（无尺寸缓存）保持全尺寸解码，解码后回填尺寸缓存，稳态吃降采样红利。
        var decodeTargetWidth = SelectDecodeTargetWidth(
            knownSize,
            _lastMeasuredContentWidth,
            (this.VisualRoot as global::Avalonia.Rendering.IPresentationSource)?.RenderScaling ?? 1);

        try
        {
            token.ThrowIfCancellationRequested();
            var loaded = await Task.Run(
                () => LoadBytesAsync(source, imageBasePath, resolvedPath, cacheGeneration, token),
                token);
            token.ThrowIfCancellationRequested();
            var prepared = await PrepareAsync(loaded.Source, loaded.CacheKey, cacheGeneration, token,
                bitmapDecoder: decodeTargetWidth is { } target
                    ? bytes => Bitmap.DecodeToWidth(new MemoryStream(bytes), target)
                    : null);
            var fileName = loaded.Source.FileName;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (version != _loadVersion || token.IsCancellationRequested)
                {
                    prepared.Bitmap.Dispose();
                    return;
                }

                var isAnimated = loaded.Source.IsGif && prepared.FrameCount > 1;
                MemoryStream? animatedStream = null;
                var content = loaded.Source.IsSvg
                    ? CreateSvgContent(prepared.Bitmap)
                    : isAnimated
                        ? CreateAnimatedGifContent(loaded.Source.Bytes, prepared.Bitmap, out animatedStream)
                        : CreateBitmapContent(prepared.Bitmap);

                var oldBitmap = _bitmap;
                var oldAnimatedStream = _animatedStream;
                _bitmap = prepared.Bitmap;
                _animatedStream = animatedStream;
                _imageBytes = loaded.Source.Bytes;
                _previewBytes = prepared.PreviewBytes;
                _fileName = fileName;
                _isSvg = loaded.Source.IsSvg;
                _isGif = loaded.Source.IsGif;
                _isAnimated = isAnimated;

                SetContent(content);
                // LoadAsync 的读取在后台线程，持久化枚举也使用同一把锁；写入必须同样受锁保护。
                lock (ImageByteCacheGate)
                {
                    ImageDimensionCache[loaded.CacheKey] = _imagePixelSize;
                }
                PersistImageDimensions();
                MarkLoadSucceeded(loaded.CacheKey);
                InvokeContentLoaded();
                oldBitmap?.Dispose();
                oldAnimatedStream?.Dispose();
            });
        }
        catch (OperationCanceledException ex)
        {
        }
        catch (FileNotFoundException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImage] {ex}", ex);
            MarkLoadFailed(cacheKey);
            await ShowFallbackAsync(
                version,
                string.Format(MarkdownLocalization.GetResource(CodeWF.Avalonia.Markdown.MarkdownL.ImageFileNotFound), ex.FileName ?? source));
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImage] {ex}", ex);
            MarkLoadFailed(cacheKey);
            await ShowFallbackAsync(
                version,
                string.Format(MarkdownLocalization.GetResource(CodeWF.Avalonia.Markdown.MarkdownL.ImageLoadFailed), AltText ?? source));
        }
        finally
        {
            if (ReferenceEquals(_loadCts, loadCts))
            {
                _loadCts = null;
            }

            loadCts.Dispose();
        }
    }

    internal static async Task<PreparedMarkdownImage> PrepareAsync(
        MarkdownImageSource source,
        string cacheKey,
        long cacheGeneration,
        CancellationToken cancellationToken,
        Func<MarkdownImageSource, byte[]>? previewEncoder = null,
        Func<byte[], Bitmap>? bitmapDecoder = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var previewBytes = previewEncoder is null
                ? ResolvePreviewBytes(cacheKey, source, cacheGeneration)
                : previewEncoder(source);
            using var stream = new MemoryStream(previewBytes);
            var bitmap = bitmapDecoder is null ? new Bitmap(stream) : bitmapDecoder(previewBytes);
            var frameCount = source.IsGif ? CountGifFrames(source.Bytes) : 1;
            return new PreparedMarkdownImage(bitmap, previewBytes, frameCount);
        }, cancellationToken);
    }

    /// <summary>
    /// 取静态预览字节：SVG/GIF 需要光栅化，结果按缓存 Key 复用，
    /// 让被回收后重新物化的图片块跳过解析与光栅化。
    /// </summary>
    private static byte[] ResolvePreviewBytes(string cacheKey, MarkdownImageSource loadResult, long cacheGeneration)
    {
        if (!loadResult.IsSvg && !loadResult.IsGif)
        {
            return loadResult.Bytes;
        }

        if (TryGetCachedPreviewBytes(cacheKey, out var cached))
        {
            return cached;
        }

        var previewBytes = MarkdownImageRasterizer.RenderToPngBytes(loadResult);
        AddPreviewBytesToCache(cacheKey, previewBytes, cacheGeneration);
        return previewBytes;
    }

    /// <summary>GIF 只有一帧时按静态图渲染，避免为一张图启动动画时钟。</summary>
    private static int CountGifFrames(byte[] bytes)
    {
        try
        {
            using var sourceData = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(sourceData);
            return codec?.FrameCount ?? 1;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImage] {ex}", ex);
            return 1;
        }
    }

    private async Task<LoadedMarkdownImage> LoadBytesAsync(
        string source,
        string? imageBasePath,
        string? resolvedPath,
        long cacheGeneration,
        CancellationToken token)
    {
        var cacheKey = MarkdownImageSourceLoader.CreateCacheKey(
            source,
            imageBasePath,
            resolvedPath is null ? null : _ => resolvedPath);
        if (TryGetCachedImageBytes(cacheKey, out var cached))
        {
            return new LoadedMarkdownImage(cached, cacheKey);
        }

        var result = await MarkdownImageSourceLoader.LoadAsync(
            source,
            imageBasePath,
            token,
            resolveLocalSource: resolvedPath is null ? null : _ => resolvedPath,
            writeDiskCache: false);
        AddImageBytesToCache(cacheKey, result, cacheGeneration);
        TryStoreRemoteDiskCache(source, resolvedPath, result.Bytes, cacheGeneration);
        return new LoadedMarkdownImage(result, cacheKey);
    }

    internal static void TryStoreRemoteDiskCache(
        string source,
        string? resolvedPath,
        byte[] bytes,
        long cacheGeneration)
    {
        if (resolvedPath is not null
            || !Uri.TryCreate(source.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return;
        }

        lock (ImageByteCacheGate)
        {
            if (cacheGeneration == _imageCacheGeneration)
            {
                MarkdownImageDiskCache.Store("remote|" + uri, bytes);
            }
        }
    }

    private string? TryResolveLocalSource(string source)
    {
        var resolver = ImageSourceResolver;
        if (resolver is null
            || !Uri.TryCreate(source, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        return resolver(source);
    }

    #region 引用文件变化的精确重载

    // 场景：文档没变、被引用的本地图片在外部被改写（绘图工具重存/构建产物更新）。
    // 缓存键本身已含文件大小+写入时间（CreateLocalFileCacheKey），重算键必然穿透缓存，
    // 缺的只是「有人告诉图片控件该重算了」——在这里按变更路径精确重载，不命中零成本。
    private static readonly List<WeakReference<MarkdownImage>> LiveImages = new();
    private static readonly object LiveImagesGate = new();

    private static void RegisterLiveImage(MarkdownImage image)
    {
        lock (LiveImagesGate)
        {
            for (var i = 0; i < LiveImages.Count; i++)
            {
                if (LiveImages[i].TryGetTarget(out var existing) && ReferenceEquals(existing, image)) return;
            }

            LiveImages.Add(new WeakReference<MarkdownImage>(image));
        }
    }

    private static void UnregisterLiveImage(MarkdownImage image)
    {
        lock (LiveImagesGate)
        {
            for (var i = LiveImages.Count - 1; i >= 0; i--)
            {
                if (!LiveImages[i].TryGetTarget(out var existing) || ReferenceEquals(existing, image))
                {
                    LiveImages.RemoveAt(i);
                }
            }
        }
    }

    /// <summary>
    /// 外部文件变化后的精确重载：仅重载「当前引用着该文件」的在树图片实例。
    /// 必须在 UI 线程调用（QueueLoad 操作实例状态）。虚拟化离树/已回收实例不在登记表里，
    /// 不会白跑；重物化实例走自己的加载链路，天然拿到新键。
    /// </summary>
    internal static void ReloadReferencing(IReadOnlyCollection<string> changedPaths)
    {
        if (changedPaths.Count == 0) return;
        MarkdownImage[] snapshot;
        lock (LiveImagesGate)
        {
            LiveImages.RemoveAll(weak => !weak.TryGetTarget(out _));
            snapshot = LiveImages
                .Select(weak => weak.TryGetTarget(out var image) ? image : null)
                .OfType<MarkdownImage>()
                .ToArray();
        }

        foreach (var image in snapshot)
        {
            if (changedPaths.Any(image.ReferencesLocalPath))
            {
                image.QueueLoad();
            }
        }
    }

    /// <summary>本实例是否引用着 changedPath：用缓存键同款解析链取键，取键首段（本地文件全路径）比对。
    /// 远程/数据 URI 的键不含该路径段，自然不命中。</summary>
    internal bool ReferencesLocalPath(string changedPath)
    {
        var source = Source?.Trim();
        if (string.IsNullOrWhiteSpace(source)) return false;
        var resolvedPath = TryResolveLocalSource(source);
        var cacheKey = MarkdownImageSourceLoader.CreateCacheKey(
            source, ImageBasePath, resolvedPath is not null ? _ => resolvedPath : null);
        var separator = cacheKey.IndexOf('|');
        if (separator <= 0) return false;
        var keyPath = cacheKey[..separator];
        return string.Equals(keyPath, changedPath,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>测试观测点：最近一次加载排队的版本号。</summary>
    internal long CurrentLoadVersion => Interlocked.Read(ref _loadVersion);

    #endregion

    internal static bool TryGetCachedImageBytes(string source, out MarkdownImageSource result)
    {
        lock (ImageByteCacheGate)
        {
            if (!ImageByteCache.TryGetValue(source, out result!))
            {
                return false;
            }

            ImageByteCacheOrder.Remove(source);
            ImageByteCacheOrder.AddLast(source);
            return true;
        }
    }

    internal static void AddImageBytesToCache(
        string source,
        MarkdownImageSource result,
        long cacheGeneration)
    {
        lock (ImageByteCacheGate)
        {
            if (cacheGeneration != _imageCacheGeneration || result.Bytes.LongLength > MaxImageByteCacheBytes)
            {
                return;
            }

            if (ImageByteCache.TryGetValue(source, out var existing))
            {
                _imageByteCacheBytes -= existing.Bytes.LongLength;
                ImageByteCacheOrder.Remove(source);
                ImageByteCache[source] = result;
            }
            else
            {
                ImageByteCache[source] = result;
            }

            ImageByteCacheOrder.AddLast(source);
            _imageByteCacheBytes += result.Bytes.LongLength;
            while (_imageByteCacheBytes > MaxImageByteCacheBytes && ImageByteCacheOrder.First is { } oldest)
            {
                ImageByteCacheOrder.RemoveFirst();
                if (ImageByteCache.Remove(oldest.Value, out var removed))
                {
                    _imageByteCacheBytes -= removed.Bytes.LongLength;
                }
            }
        }
    }

    internal static bool TryGetCachedPreviewBytes(string cacheKey, out byte[] previewBytes)
    {
        lock (ImagePreviewCacheGate)
        {
            if (!ImagePreviewCache.TryGetValue(cacheKey, out previewBytes!))
            {
                return false;
            }

            ImagePreviewCacheOrder.Remove(cacheKey);
            ImagePreviewCacheOrder.AddLast(cacheKey);
            return true;
        }
    }

    internal static void AddPreviewBytesToCache(
        string cacheKey,
        byte[] previewBytes,
        long cacheGeneration)
    {
        lock (ImagePreviewCacheGate)
        {
            if (cacheGeneration != _imageCacheGeneration || previewBytes.LongLength > MaxImagePreviewCacheBytes)
            {
                return;
            }

            if (ImagePreviewCache.TryGetValue(cacheKey, out var existing))
            {
                _imagePreviewCacheBytes -= existing.LongLength;
                ImagePreviewCacheOrder.Remove(cacheKey);
            }

            ImagePreviewCache[cacheKey] = previewBytes;
            ImagePreviewCacheOrder.AddLast(cacheKey);
            _imagePreviewCacheBytes += previewBytes.LongLength;
            while (_imagePreviewCacheBytes > MaxImagePreviewCacheBytes && ImagePreviewCacheOrder.First is { } oldest)
            {
                ImagePreviewCacheOrder.RemoveFirst();
                if (ImagePreviewCache.Remove(oldest.Value, out var removed))
                {
                    _imagePreviewCacheBytes -= removed.LongLength;
                }
            }
        }
    }

    internal static void InvalidateRemoteCaches()
    {
        Interlocked.Increment(ref _imageCacheGeneration);
        lock (ImageByteCacheGate)
        {
            ImageByteCache.Clear();
            ImageByteCacheOrder.Clear();
            _imageByteCacheBytes = 0;
        }
        lock (ImagePreviewCacheGate)
        {
            ImagePreviewCache.Clear();
            ImagePreviewCacheOrder.Clear();
            _imagePreviewCacheBytes = 0;
        }
        lock (FailedLoadGate)
        {
            FailedLoadMilliseconds.Clear();
        }
        MarkdownImageDiskCache.Clear();
    }

    private void OnImagePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
        {
            return;
        }

        _pressedPoint = e.GetPosition(this);
        _isPointerDragging = false;
    }

    private void OnImagePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedPoint is not { } pressedPoint)
        {
            return;
        }

        var currentPoint = e.GetPosition(this);
        if (Math.Abs(currentPoint.X - pressedPoint.X) > 4 || Math.Abs(currentPoint.Y - pressedPoint.Y) > 4)
        {
            _isPointerDragging = true;
        }
    }

    private void OnImagePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var shouldOpen = e.InitialPressMouseButton == MouseButton.Left && !_isPointerDragging;
        _pressedPoint = null;
        _isPointerDragging = false;

        if (!shouldOpen)
        {
            return;
        }

        e.Handled = true;
        switch (ResolveClickAction())
        {
            case ImageClickAction.SourceEdit:
                BeginSourceEdit();
                break;
            case ImageClickAction.PreviewWindow:
                OpenPreviewWindow();
                break;
            case ImageClickAction.ReadingZoom:
                OpenReadingZoomDialog();
                break;
        }
    }

    private enum ImageClickAction
    {
        SourceEdit,
        PreviewWindow,
        ReadingZoom,
        None
    }

    /// <summary>
    /// 图片点击行为：编辑态 MarkdownViewer（IsDiagramEditingEnabled=true）中独立成段的图片
    /// 在图上方展开源码编辑（Typora 式，回写走 MermaidEditing.EditCommitted 同一通道）；
    /// 纯阅读（=false）独立成段的图片弹出放大查看对话框（纯查看，与 Mermaid 阅读态一致，
    /// 即时编辑块内预览经 IsMediaZoomEnabled=false 保持无交互，点击交给块编辑流程）；
    /// 行内图片、幻灯片等嵌入场景（无源码区间）以及 Viewer 之外的独立使用保持原有
    /// 点击放大窗（MarkdownImagePreviewWindow，带缩放/旋转/另存）。
    /// </summary>
    private ImageClickAction ResolveClickAction()
    {
        var viewer = this.GetVisualAncestors().OfType<MarkdownViewer>().FirstOrDefault();
        if (viewer is null || MarkdownImageEdit.GetSourceSpan(this) is null || _sourceInput is null)
        {
            return ImageClickAction.PreviewWindow;
        }

        if (viewer.IsDiagramEditingEnabled)
        {
            return ImageClickAction.SourceEdit;
        }

        return viewer.IsMediaZoomEnabled ? ImageClickAction.ReadingZoom : ImageClickAction.None;
    }

    /// <summary>展开图上方源码框；已在编辑中时仅重新聚焦输入框。</summary>
    private void BeginSourceEdit()
    {
        if (_sourceEditing)
        {
            _sourceInput?.Focus();
            return;
        }

        var viewer = this.GetVisualAncestors().OfType<MarkdownViewer>().FirstOrDefault();
        if (_sourceInput is null
            || viewer?.Markdown is not { } markdown
            || MarkdownImageEdit.GetSourceSpan(this) is not { } span
            || span.Start < 0
            || span.Start + span.Length > markdown.Length)
        {
            return;
        }

        _sourceEditing = true;
        _sourceViewer = viewer;
        _sourceSpan = span;
        _editMarkdown = markdown;
        _editSyntax = markdown.Substring(span.Start, span.Length);
        _editSource = Source;
        _editAlt = AltText;
        _sourcePreviewPending = false;
        _sourceInput.Text = _editSyntax;

        // 源码框配色跟随 Viewer 主题属性（与 MermaidDiagramView 对源码框的 BindTheme 同一套来源）。
        foreach (var binding in _sourceBindings)
        {
            binding.Dispose();
        }

        _sourceBindings.Clear();
        _sourceBindings.Add(_sourceInput.Bind(TextBox.ForegroundProperty, viewer.GetObservable(MarkdownViewer.ForegroundProperty)));
        _sourceBindings.Add(_sourceInput.Bind(TextBox.BackgroundProperty, viewer.GetObservable(MarkdownViewer.CodeBackgroundBrushProperty)));
        _sourceBindings.Add(_sourceInput.Bind(TextBox.BorderBrushProperty, viewer.GetObservable(MarkdownViewer.BorderLineBrushProperty)));
        _sourceBindings.Add(_sourceInput.Bind(TextBox.FontFamilyProperty, viewer.GetObservable(MarkdownViewer.CodeFontFamilyProperty)));

        _sourceInput.IsVisible = true;
        _sourceViewer.PropertyChanged += OnSourceViewerChanged;
        _sourceTopLevel = TopLevel.GetTopLevel(this);
        _sourceTopLevel?.RemoveHandler(PointerPressedEvent, OnSourceOutsidePointer);
        _sourceTopLevel?.AddHandler(PointerPressedEvent, OnSourceOutsidePointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        _sourceInput.Focus();
        _sourceInput.CaretIndex = _sourceInput.Text?.Length ?? 0;
    }

    /// <summary>提交源码：通过 MermaidEditing.EditCommitted 同一事件通道回写宿主（原文不匹配即拒绝过期回写）。</summary>
    internal void CommitSourceEdit()
    {
        if (!_sourceEditing)
        {
            return;
        }

        _sourceEditing = false;
        _sourcePreviewTimer.Stop();
        _sourcePreviewPending = false;
        TeardownSourceEdit();
        var viewer = _sourceViewer;
        var span = _sourceSpan;
        var original = _editMarkdown;
        var syntax = _editSyntax;
        _sourceViewer = null;
        _sourceSpan = null;
        _editMarkdown = null;
        _editSyntax = null;
        _editSource = null;
        _editAlt = null;
        if (viewer is null || span is null || original is null || syntax is null || viewer.Markdown != original)
        {
            return;
        }

        var replacement = _sourceInput?.Text ?? string.Empty;
        if (string.Equals(replacement, syntax, StringComparison.Ordinal))
        {
            return;
        }

        var start = Math.Clamp(span.Start, 0, original.Length);
        var end = Math.Clamp(start + span.Length, start, original.Length);
        viewer.RaiseEvent(new MermaidEditEventArgs(original, original[..start] + replacement + original[end..], start));
    }

    /// <summary>Esc 取消：恢复点击前的图片显示，不产生文档回写。</summary>
    private void CancelSourceEdit()
    {
        if (!_sourceEditing)
        {
            return;
        }

        _sourceEditing = false;
        _sourcePreviewTimer.Stop();
        _sourcePreviewPending = false;
        TeardownSourceEdit();
        _sourceViewer = null;
        _sourceSpan = null;
        _editMarkdown = null;
        _editSyntax = null;
        Source = _editSource;
        AltText = _editAlt;
        _editSource = null;
        _editAlt = null;
    }

    private void TeardownSourceEdit()
    {
        _sourceTopLevel?.RemoveHandler(PointerPressedEvent, OnSourceOutsidePointer);
        _sourceTopLevel = null;
        if (_sourceViewer is { } viewer)
        {
            viewer.PropertyChanged -= OnSourceViewerChanged;
        }

        foreach (var binding in _sourceBindings)
        {
            binding.Dispose();
        }

        _sourceBindings.Clear();
        if (_sourceInput is { } input)
        {
            input.IsVisible = false;
        }
    }

    /// <summary>文档在编辑期间被外部改动：立即收起并拒绝过期回写（与 MermaidDiagramView 同策略）。</summary>
    private void OnSourceViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == MarkdownViewer.MarkdownProperty || args.Property == MarkdownViewer.ImageBasePathProperty)
        {
            CommitSourceEdit();
        }
    }

    private void OnSourceOutsidePointer(object? sender, PointerPressedEventArgs args)
    {
        // 从顶层监听，工具条/侧栏以及已处理过指针的控件也能结束图片源码编辑。
        if (args.Source is Visual visual && (ReferenceEquals(visual, this) || visual.GetVisualAncestors().Contains(this)))
        {
            return;
        }

        CommitSourceEdit();
    }

    private void OnSourceInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_sourceEditing)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            CancelSourceEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Control)
        {
            // 图片源码一行为主：回车（含 Ctrl+Enter，与 Mermaid 源码提交一致）即提交。
            CommitSourceEdit();
            e.Handled = true;
        }
    }

    /// <summary>
    /// 编辑中按语法可用性做实时预览（300ms 防抖，与 MermaidDiagramView 的预览节奏一致）：
    /// 语法不完整时保持当前画面，避免半截路径把图片打成加载失败。
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex SourceSyntax =
        new(@"^\s*!\[(?<alt>[^\]]*)\]\(\s*<?(?<url>[^)\s>]*)>?(?:\s+""(?<title>[^""]*)"")?\s*\)\s*$",
            System.Text.RegularExpressions.RegexOptions.Compiled);

    private void ApplySourcePreview()
    {
        if (_sourceInput?.Text is not { } text
            || SourceSyntax.Match(text) is not { Success: true } match)
        {
            return;
        }

        var source = match.Groups["url"].Value;
        var alt = match.Groups["alt"].Value;
        if (!string.Equals(Source, source, StringComparison.Ordinal))
        {
            Source = source;
            AltText = alt;
        }
    }

    /// <summary>保存、关闭或切换文档前提交仍有焦点的图片源码（宿主经 MermaidEditing.CommitPendingEdits 调用）。</summary>
    internal void CommitPendingSourceEdit() => CommitSourceEdit();

    private void OpenPreviewWindow()
    {
        if (_bitmap is null || _previewBytes is null)
        {
            return;
        }

        Bitmap previewBitmap;
        try
        {
            using var previewStream = new MemoryStream(_previewBytes);
            previewBitmap = new Bitmap(previewStream);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImage] {ex}", ex);
            return;
        }

        var title = !string.IsNullOrWhiteSpace(AltText) ? AltText : Source;
        var window = new MarkdownImagePreviewWindow(
            previewBitmap,
            _imageBytes ?? _previewBytes,
            _fileName ?? (_isSvg ? "markdown-image.svg" : _isGif ? "markdown-image.gif" : "markdown-image.png"),
            title,
            _isSvg,
            _isAnimated);
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            window.Show(owner);
        }
        else
        {
            window.Show();
        }
    }

    /// <summary>
    /// 纯阅读的放大查看对话框（纯查看）：同一图片源在 ~80% 可用区域的遮罩层里展示，
    /// SVG 走矢量渲染、动图继续播帧，点遮罩或 Esc 关闭。与 <see cref="OpenPreviewWindow"/>
    /// 的区别：阅读放大挂在宿主窗口 OverlayLayer 内、无工具条；预览窗是独立窗口。
    /// </summary>
    private void OpenReadingZoomDialog()
    {
        if (_bitmap is null || _previewBytes is null)
        {
            return;
        }

        Bitmap previewBitmap;
        try
        {
            using var previewStream = new MemoryStream(_previewBytes);
            previewBitmap = new Bitmap(previewStream);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImage] {ex}", ex);
            return;
        }

        var bytes = _imageBytes ?? _previewBytes;
        Control content;
        IDisposable? cleanup = null;
        if (_isSvg)
        {
            // 矢量渲染：放大后文字与线条不发糊（失败时工厂内部回落预览位图）。
            content = MarkdownImagePreviewWindow.CreateSvgContent(bytes, previewBitmap);
        }
        else if (_isAnimated)
        {
            content = MarkdownImagePreviewWindow.CreateAnimatedGifContent(bytes, previewBitmap, out var stream);
            cleanup = stream;
        }
        else
        {
            content = MarkdownImagePreviewWindow.CreateBitmapContent(previewBitmap);
        }

        // 遮罩内大图按卡片适配（Uniform），避免 Fill 在非等比卡片里拉伸变形。
        switch (content)
        {
            case Image image:
                image.Stretch = Stretch.Uniform;
                break;
            case global::Avalonia.Svg.Skia.Svg svg:
                svg.Stretch = Stretch.Uniform;
                break;
        }

        var viewer = this.GetVisualAncestors().OfType<MarkdownViewer>().FirstOrDefault();
        MarkdownMediaZoomDialog.Show(TopLevel.GetTopLevel(this), content, viewer, cleanup, detachWatch: this);
    }

    private Control CreateBitmapContent(Bitmap bitmap)
    {
        var image = new Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ApplyImageChrome(image, bitmap);
        AttachImageClick(image);
        return image;
    }

    private Control CreateSvgContent(Bitmap previewBitmap)
    {
        return CreateBitmapContent(previewBitmap);
    }

    private Control CreateAnimatedGifContent(byte[] gifBytes, Bitmap previewBitmap, out MemoryStream animatedStream)
    {
        animatedStream = new MemoryStream(gifBytes, writable: false);
        var image = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ImageBehavior.SetAnimatedSource(image, new AnimatedImageSourceStream(animatedStream));
        ImageBehavior.SetRepeatBehavior(image, RepeatBehavior.Forever);
        ApplyImageChrome(image, previewBitmap);
        AttachImageClick(image);
        return image;
    }

    /// <summary>
    /// 像素尺寸缓存（cacheKey → 解码后像素尺寸）：块解体/重物化重建控件时，
    /// 命中即同步恢复真实宽高，避免 0 高起步 → 解码后跳变的 extent 振荡布局风暴。
    /// 进程内缓存之外还持久化到磁盘（<see cref="DimensionCachePathResolver"/> 由宿主
    /// 提供路径）：应用重启后首轮滚动不再重演图片 0→满高跳变。
    /// </summary>
    private static readonly Dictionary<string, Size> ImageDimensionCache = new(StringComparer.Ordinal);

    /// <summary>尺寸缓存持久化文件路径解析器（宿主启动时设置；未设置则不持久化）。</summary>
    public static Func<string>? DimensionCachePathResolver { get; set; }

    private static bool _dimensionCacheLoaded;

    private static void PersistImageDimensions()
    {
        try
        {
            var path = DimensionCachePathResolver?.Invoke();
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }
            lock (ImageByteCacheGate)
            {
                var lines = ImageDimensionCache.Select(kv =>
                    $"{kv.Key}	{(int)kv.Value.Width}	{(int)kv.Value.Height}");
                File.WriteAllLines(path, lines);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // 持久化失败不影响功能：进程内缓存仍有效。
        }
    }

    private static void LoadImageDimensions()
    {
        // 首次读取与后续缓存写入/持久化共用同一把锁：不能先发布 loaded=true 再慢慢读文件，
        // 否则并发解码线程会误以为缓存已初始化，跳过尺寸命中并触发 0→真实高度的布局跳变。
        lock (ImageByteCacheGate)
        {
            if (_dimensionCacheLoaded)
            {
                return;
            }

            _dimensionCacheLoaded = true;
            try
            {
                var path = DimensionCachePathResolver?.Invoke();
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    return;
                }

                foreach (var line in File.ReadLines(path))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 3
                        && int.TryParse(parts[1], out var width)
                        && int.TryParse(parts[2], out var height)
                        && width > 0 && height > 0)
                    {
                        ImageDimensionCache[parts[0]] = new Size(width, height);
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException)
            {
                // 文件损坏等场景静默放弃：进程内缓存照常工作。
            }
        }
    }

    internal static bool TryGetImageDimensions(string cacheKey, out Size size)
    {
        LoadImageDimensions();
        lock (ImageByteCacheGate)
        {
            return ImageDimensionCache.TryGetValue(cacheKey, out size) && size.Width > 0;
        }
    }

    internal static void ResetDimensionCacheForTests()
    {
        lock (ImageByteCacheGate)
        {
            ImageDimensionCache.Clear();
            _dimensionCacheLoaded = false;
        }
    }

    /// <summary>按已知像素尺寸预建等宽等高占位（解码完成后由真实内容替换，视觉无跳变）。</summary>
    private Control CreateSizedImageHolder(Size pixelSize)
    {
        var (width, height) = CalculateDisplaySize(pixelSize.Width, pixelSize.Height);
        var image = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = double.IsNaN(Width) || Width <= 0 ? width : Width,
            Height = double.IsNaN(Height) || Height <= 0 ? height : Height
        };
        ApplyImageChrome(image, pixelSize);
        return image;
    }

    private void ApplyImageChrome(Control control, Bitmap bitmap) =>
        ApplyImageChrome(control, new Size(bitmap.PixelSize.Width, bitmap.PixelSize.Height));

    private void ApplyImageChrome(Control control, Size pixelSize)
    {
        _imagePixelSize = pixelSize;
        control.Classes.Add(MarkdownStyleKeys.ImageContent);
        control.MaxWidth = DefaultMaxImageWidth;
        control.MaxHeight = DefaultMaxImageHeight;
        control.Margin = new Thickness(0, 6, 0, 10);

        var (width, height) = CalculateDisplaySize(pixelSize.Width, pixelSize.Height);
        control.Width = width;
        control.Height = height;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_contentHost?.Content is Image image && _imagePixelSize.Width > 0)
        {
            // 行内（InlineUIContainer 嵌在段落里）禁用无条件贴满：fill 宽度随可用宽缩放，
            // 与「内容高→滚动条出现→宽变窄→图变矮→高<视口→滚动条消失」形成宽度反馈
            // 振荡（2026-12-02 真机闪烁实锤）。行内判定用附着时缓存的 _inlineHosted
            // （量测可能先于附着，现场判祖先链会两态翻转）。
            // 行内大图自适应块级化：自然宽超过可用宽近半时按块级贴满——图占满整行、
            // 后续文字被挤到下一行，观感与普通图片块一致（用户语义：大图不与文字混排）。
            // 阈值 0.45（而非 0.5）避免 900/969 这类边界在滚动条伸缩下反复跨越阈值。
            var natural = CalculateDisplaySize(_imagePixelSize.Width, _imagePixelSize.Height);
            var inlineHosted = _inlineHosted == true;
            var fill = Sizing == MarkdownImageSizing.FillAvailableWidth
                       && double.IsFinite(availableSize.Width)
                       && (!inlineHosted
                           || natural.Width > Math.Max(1, availableSize.Width) * 0.45);
            var width = fill ? Math.Max(1, availableSize.Width - image.Margin.Left - image.Margin.Right) : natural.Width;
            _lastMeasuredContentWidth = width;
            image.MaxWidth = fill ? double.PositiveInfinity : DefaultMaxImageWidth;
            image.MaxHeight = fill ? double.PositiveInfinity : DefaultMaxImageHeight;
            image.Width = width;
            image.Height = fill ? width * _imagePixelSize.Height / _imagePixelSize.Width : natural.Height;
        }
        return base.MeasureOverride(availableSize);
    }

    private (double Width, double Height) CalculateDisplaySize(double imageWidth, double imageHeight)
    {
        imageWidth = Math.Max(1, imageWidth);
        imageHeight = Math.Max(1, imageHeight);

        if (!double.IsNaN(Width) && Width > 0 && !double.IsNaN(Height) && Height > 0)
        {
            var scale = Math.Min(Width / imageWidth, Height / imageHeight);
            return (imageWidth * scale, imageHeight * scale);
        }

        if (!double.IsNaN(Width) && Width > 0)
        {
            var scale = Width / imageWidth;
            return (Width, imageHeight * scale);
        }

        if (!double.IsNaN(Height) && Height > 0)
        {
            var scale = Height / imageHeight;
            return (imageWidth * scale, Height);
        }

        var maxWidth = double.IsNaN(MaxWidth) || double.IsInfinity(MaxWidth) || MaxWidth <= 0
            ? DefaultMaxImageWidth
            : MaxWidth;
        var maxHeight = double.IsNaN(MaxHeight) || double.IsInfinity(MaxHeight) || MaxHeight <= 0
            ? DefaultMaxImageHeight
            : MaxHeight;
        var maxScale = Math.Min(1, Math.Min(maxWidth / imageWidth, maxHeight / imageHeight));
        return (imageWidth * maxScale, imageHeight * maxScale);
    }

    private void AttachImageClick(Control control)
    {
        control.AddHandler(
            InputElement.PointerPressedEvent,
            OnImagePointerPressed,
            RoutingStrategies.Bubble);
        control.AddHandler(
            InputElement.PointerMovedEvent,
            OnImagePointerMoved,
            RoutingStrategies.Bubble);
        control.AddHandler(
            InputElement.PointerReleasedEvent,
            OnImagePointerReleased,
            RoutingStrategies.Bubble);
    }

    private async Task ShowFallbackAsync(long version, string text)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (version != _loadVersion)
            {
                return;
            }

            var oldBitmap = _bitmap;
            var oldAnimatedStream = _animatedStream;
            _bitmap = null;
            _animatedStream = null;
            _imageBytes = null;
            _previewBytes = null;
            _fileName = null;
            _isSvg = false;
            _isGif = false;
            _isAnimated = false;

            var fallback = new Border
            {
                Child = new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            fallback.Classes.Add(MarkdownStyleKeys.ImageFallback);
            if (fallback.Child is TextBlock textBlock)
            {
                textBlock.Classes.Add(MarkdownStyleKeys.ImageFallbackText);
            }

            SetContent(fallback);
            InvokeContentLoaded();
            oldBitmap?.Dispose();
            oldAnimatedStream?.Dispose();
        });
    }

    private void SetContent(Control? content)
    {
        if (_contentHost is not null)
        {
            _contentHost.Content = content;
            _contentHost.InvalidateMeasure();
        }

        InvalidateMeasure();
        InvalidateArrange();
    }
}
