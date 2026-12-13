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

    
    
    
    private const long DefaultFailedLoadTtlMilliseconds = 30_000;
    private static readonly Dictionary<string, long> FailedLoadMilliseconds = new(StringComparer.Ordinal);
    private static readonly object FailedLoadGate = new();

        internal static Func<long> FailedLoadClock { get; set; } = static () => Environment.TickCount64;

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
        private bool _hasCompletedLoad;
    private string? _completedSource;
        private bool? _inlineHosted;
        private int _rehostAttempts;
    private Point? _pressedPoint;
    private bool _isPointerDragging;
    private Size _imagePixelSize;

        private double _lastMeasuredContentWidth;

    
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

        public event EventHandler? ContentLoaded;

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

        private void TryRehostIntoTextHost()
    {
        var host = this.GetVisualAncestors().OfType<SelectableTextBlock>().FirstOrDefault();
        if (host is null || host.Bounds.Height >= DesiredSize.Height) return;
        
        if (++_rehostAttempts > 3) return;
        
        
        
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
        
        
        
        
        _inlineHosted = this.GetVisualAncestors().OfType<SelectableTextBlock>().Any();
        
        
        
        ApplyTemplate();
        
        
        
        
        
        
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
        
        CommitSourceEdit();
        
        
        
        
        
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

        
        
        
        if (TryGetImageDimensions(cacheKey, out var knownSize))
        {
            _imagePixelSize = knownSize;
            SetContent(CreateSizedImageHolder(knownSize));
        }

        
        if (IsNegativeCached(cacheKey))
        {
            await ShowFallbackAsync(
                version,
                string.Format(MarkdownLocalization.GetResource(CodeWF.Avalonia.Markdown.MarkdownL.ImageLoadFailed), AltText ?? source));
            return;
        }

        
        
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

        private void OnSourceViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == MarkdownViewer.MarkdownProperty || args.Property == MarkdownViewer.ImageBasePathProperty)
        {
            CommitSourceEdit();
        }
    }

    private void OnSourceOutsidePointer(object? sender, PointerPressedEventArgs args)
    {
        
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
            
            CommitSourceEdit();
            e.Handled = true;
        }
    }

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

        private static readonly Dictionary<string, Size> ImageDimensionCache = new(StringComparer.Ordinal);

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
            
        }
    }

    private static void LoadImageDimensions()
    {
        
        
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
