using System.Collections.Concurrent;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;

namespace StreamMark.AwAUI.Images;

public sealed record ImagePipelineOptions
{
    public ImagePolicy Policy { get; init; } = ImagePolicy.Default;
    public long MemoryBudgetBytes { get; init; } = ImageMemoryCache.DefaultByteBudget;
    public TimeSpan NegativeCacheDuration { get; init; } = TimeSpan.FromMinutes(5);
    public string? DiskCacheDirectory { get; init; }
    public long DiskCacheMaxBytes { get; init; } = ImageDiskCache.DefaultMaxBytes;
    public IReadOnlyList<IImageFetcher> Fetchers { get; init; } = [];
    public HttpMessageHandler? HttpHandler { get; init; }
    public TimeProvider? TimeProvider { get; init; }
    /// <summary>可选自定义 SVG 栅格化器；null 时自动使用 AwAUI.Svg 原生矢量渲染。</summary>
    public ISvgRasterizer? SvgRasterizer { get; init; }
    public double? DecodeDensity { get; init; }
    public bool DiskThumbnails { get; init; } = true;
    public IImageEncoder? ThumbnailEncoder { get; init; }
}

public interface IImageEncoder
{
    byte[]? Encode(Bitmap bitmap);
}

public interface ISvgRasterizer
{
    Bitmap? Rasterize(byte[] svg, int targetWidth, out PixelSize naturalSize);
}

/// <summary>图片加载管线：规范化地址 → 内存缓存 → 并发合并 → 磁盘缓存/条件再验证 → 获取 → 后台解码 → 写回缓存。</summary>
public sealed class ImagePipeline : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Url, int Bucket), InFlight> _inflight = new();
    private readonly Dictionary<string, Task<BytesResult>> _bytesInflight = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _approved = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IImageFetcher> _fetchers;
    private readonly HttpsFetcher _https;
    private readonly ISvgRasterizer? _svg;
    private readonly bool _thumbnails;
    private readonly IImageEncoder? _thumbnailEncoder;
    private readonly CancellationTokenSource _lifetime = new();
    private volatile ImagePolicy _policy;
    private double _decodeDensity;
    private long _networkRequests;
    private long _memoryHits;
    private long _diskHits;
    private long _revalidations;
    private long _notModified;
    private long _decodes;
    private long _thumbnailHits;
    private int _disposed;

    public ImagePipeline(ImagePipelineOptions? options = null)
    {
        options ??= new ImagePipelineOptions();
        _policy = options.Policy ?? ImagePolicy.Default;
        var time = options.TimeProvider ?? TimeProvider.System;
        Memory = new ImageMemoryCache(options.MemoryBudgetBytes, options.NegativeCacheDuration, time);
        if (!string.IsNullOrWhiteSpace(options.DiskCacheDirectory))
        {
            Disk = new ImageDiskCache(options.DiskCacheDirectory, options.DiskCacheMaxBytes, time);
        }
        _https = options.HttpHandler is { } handler ? new HttpsFetcher(handler, disposeHandler: false) : new HttpsFetcher();
        _fetchers = [.. options.Fetchers, new DataUriFetcher(), _https, new FileFetcher()];
        _svg = options.SvgRasterizer;
        _thumbnails = options.DiskThumbnails && Disk is not null;
        _thumbnailEncoder = options.ThumbnailEncoder;
        DecodeDensity = options.DecodeDensity;
    }

    public double? DecodeDensity
    {
        get => _decodeDensity > 0 ? _decodeDensity : null;
        set => _decodeDensity = value is not { } density ? 0
            : double.IsFinite(density) && density > 0 ? density : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public ImagePolicy Policy
    {
        get => _policy;
        set => _policy = value ?? throw new ArgumentNullException(nameof(value));
    }

    public ImageMemoryCache Memory { get; }
    public ImageDiskCache? Disk { get; }

    internal long NetworkRequests => Interlocked.Read(ref _networkRequests);
    internal long MemoryHits => Interlocked.Read(ref _memoryHits);
    internal long DiskHits => Interlocked.Read(ref _diskHits);
    internal long Revalidations => Interlocked.Read(ref _revalidations);
    internal long NotModifiedCount => Interlocked.Read(ref _notModified);
    internal long Decodes => Interlocked.Read(ref _decodes);
    internal long ThumbnailHits => Interlocked.Read(ref _thumbnailHits);

    public void Approve(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        _approved[host.Trim()] = 0;
    }

    public bool IsApproved(string host) => _approved.ContainsKey(host.Trim());

    public void ForgetFailure(string url)
    {
        if (TryNormalize(url, out var normalized, out _, out _))
        {
            Memory.ForgetFailure(normalized);
        }
    }

    public static int GetDecodeBucket(int decodeWidth) => ImageDecoder.Bucket(decodeWidth);

    public static string? NormalizeUrl(string url) => TryNormalize(url, out var normalized, out _, out _) ? normalized : null;

    public ImageLease? TryGetCached(string url, int decodeWidth)
    {
        if (!TryNormalize(url, out var normalized, out _, out _))
        {
            return null;
        }
        var lease = Memory.TryAcquire(normalized, ImageDecoder.Bucket(decodeWidth));
        if (lease is not null)
        {
            Interlocked.Increment(ref _memoryHits);
        }
        return lease;
    }

    public bool TryGetPixelSize(string url, out PixelSize size)
    {
        size = default;
        if (!TryNormalize(url, out var normalized, out var uri, out var scheme))
        {
            return false;
        }
        if (Memory.TryGetPixelSize(normalized, out size))
        {
            return true;
        }
        if (scheme == "data")
        {
            if (TryReadDataUriSize(normalized, out size))
            {
                Memory.RememberPixelSize(normalized, size);
                return true;
            }
            return false;
        }
        var fetcher = FindFetcher(scheme);
        if (Disk is not null && fetcher is { IsRemote: true }
            && Disk.TryGetEntry(normalized, out var entry) && entry.PixelWidth > 0 && entry.PixelHeight > 0)
        {
            size = new PixelSize(entry.PixelWidth, entry.PixelHeight);
            Memory.RememberPixelSize(normalized, size);
            return true;
        }
        if (fetcher is FileFetcher && uri is not null && FileFetcher.TryReadPixelSize(uri, _policy, out size))
        {
            Memory.RememberPixelSize(normalized, size);
            return true;
        }
        return false;
    }

    public async Task<ImageLoadResult> LoadAsync(string url, int decodeWidth, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(url);
        if (!TryNormalize(url, out var normalized, out var uri, out var scheme))
        {
            return ImageLoadResult.Failed("invalid url");
        }
        var fetcher = FindFetcher(scheme);
        if (fetcher is null)
        {
            return ImageLoadResult.Blocked("unsupported scheme: " + scheme);
        }
        var policy = _policy;
        if (uri is not null && policy.CheckUri(uri) is { } blocked)
        {
            return ImageLoadResult.Blocked(blocked);
        }
        if (scheme == "file" && policy.AllowedFileRoots.Count == 0)
        {
            return ImageLoadResult.Blocked("file access not allowed");
        }
        var bucket = ImageDecoder.Bucket(decodeWidth);
        if (Memory.TryAcquire(normalized, bucket) is { } cached)
        {
            Interlocked.Increment(ref _memoryHits);
            return ImageLoadResult.Loaded(cached);
        }
        if (Memory.TryGetFailure(normalized, out var failure))
        {
            return ImageLoadResult.Failed(failure);
        }
        if (fetcher.IsRemote && policy.RequiresConsent(uri))
        {
            var host = uri is null ? "" : ImagePolicy.NormalizeHost(uri);
            if (!_approved.ContainsKey(host))
            {
                return ImageLoadResult.NeedsConsent(host);
            }
        }

        var key = (normalized, bucket);
        InFlight flight;
        var start = false;
        lock (_gate)
        {
            if (!_inflight.TryGetValue(key, out flight!))
            {
                flight = new InFlight();
                _inflight[key] = flight;
                start = true;
            }
            flight.Waiters++;
        }
        if (start)
        {
            var request = new ImageFetchRequest { Url = normalized, Uri = uri, Policy = policy };
            _ = Task.Run(() => RunAsync(key, flight, request, fetcher));
        }
        try
        {
            var result = await flight.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return result.Status switch
            {
                ImageLoadStatus.Loaded => ImageLoadResult.Loaded(result.Master!.AddRef()),
                ImageLoadStatus.Blocked => ImageLoadResult.Blocked(result.Reason ?? "blocked"),
                _ => ImageLoadResult.Failed(result.Reason ?? "failed"),
            };
        }
        finally
        {
            ImageLease? release = null;
            lock (_gate)
            {
                flight.Waiters--;
                if (flight.Waiters == 0 && flight.Done)
                {
                    release = flight.Master;
                    flight.Master = null;
                }
            }
            release?.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _lifetime.Cancel();
        Memory.Dispose();
        _https.Dispose();
    }

    private IImageFetcher? FindFetcher(string scheme)
    {
        foreach (var fetcher in _fetchers)
        {
            if (fetcher.CanFetch(scheme)) return fetcher;
        }
        return null;
    }

    private async Task RunAsync((string Url, int Bucket) key, InFlight flight, ImageFetchRequest request, IImageFetcher fetcher)
    {
        CoreResult result;
        try
        {
            result = await LoadCoreAsync(key.Url, key.Bucket, request, fetcher).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = new CoreResult(ImageLoadStatus.Failed, null, "canceled");
        }
        catch (Exception ex)
        {
            result = new CoreResult(ImageLoadStatus.Failed, null, "error: " + ex.Message);
            Memory.AddFailure(key.Url, result.Reason!);
        }
        ImageLease? release = null;
        lock (_gate)
        {
            _inflight.Remove(key);
            flight.Done = true;
            flight.Master = result.Master;
            if (flight.Waiters == 0)
            {
                release = result.Master;
                flight.Master = null;
            }
        }
        flight.Completion.SetResult(result);
        release?.Dispose();
    }

    private async Task<CoreResult> LoadCoreAsync(string url, int bucket, ImageFetchRequest request, IImageFetcher fetcher)
    {
        if (bucket > 0 && await TryLoadThumbnailAsync(url, bucket, request, fetcher).ConfigureAwait(false) is { } thumbnail)
        {
            return thumbnail;
        }
        var bytes = await GetBytesAsync(request, fetcher).ConfigureAwait(false);
        if (bytes.Status != ImageFetchStatus.Ok)
        {
            if (bytes.Status == ImageFetchStatus.Failed && bytes.Reason != "canceled")
            {
                Memory.AddFailure(url, bytes.Reason!);
            }
            return new CoreResult(bytes.Status == ImageFetchStatus.Blocked ? ImageLoadStatus.Blocked : ImageLoadStatus.Failed, null, bytes.Reason);
        }
        _lifetime.Token.ThrowIfCancellationRequested();
        IMarkdownImage? image;
        PixelSize decoded;
        Interlocked.Increment(ref _decodes);
        if (bytes.Format == ImageFormat.Svg)
        {
            if (_svg is not null)
            {
                var bmp = _svg.Rasterize(bytes.Data!, bucket, out var svgSize);
                if (bmp is null)
                {
                    Memory.AddFailure(url, "svg rasterize failed");
                    return new CoreResult(ImageLoadStatus.Failed, null, "svg rasterize failed");
                }
                image = new BitmapMarkdownImage(bmp);
                decoded = bmp.Size;
                if (svgSize.Width > 0) bytes = bytes with { NaturalSize = svgSize };
            }
            else
            {
                var svgImage = ImageDecoder.DecodeSvg(bytes.Data!, out var svgSize);
                if (svgImage is null)
                {
                    Memory.AddFailure(url, "svg decode failed");
                    return new CoreResult(ImageLoadStatus.Failed, null, "svg decode failed");
                }
                image = svgImage;
                decoded = svgSize;
                bytes = bytes with { NaturalSize = svgSize };
                bucket = 0; // 矢量图任意分辨率复用
            }
        }
        else
        {
            var bmp = ImageDecoder.Decode(bytes.Data!, bucket);
            if (bmp is null)
            {
                Memory.AddFailure(url, "decode failed");
                if (Disk is not null && fetcher.IsRemote)
                {
                    await Disk.RemoveAsync(url).ConfigureAwait(false);
                }
                return new CoreResult(ImageLoadStatus.Failed, null, "decode failed");
            }
            image = new BitmapMarkdownImage(bmp);
            decoded = bmp.Size;
        }
        var natural = bytes.NaturalSize ?? decoded;
        if (decoded.Width >= natural.Width && bytes.Format != ImageFormat.Svg)
        {
            natural = decoded;
            bucket = 0;
        }
        var lease = Memory.Add(url, bucket, image, decoded, natural);
        if (bucket > 0 && image.Bitmap is not null && SourceVersion(url, request, fetcher) is { } version)
        {
            var hold = lease.AddRef();
            _ = Task.Run(() => WriteThumbnailAsync(url, bucket, hold, natural, version));
        }
        return new CoreResult(ImageLoadStatus.Loaded, lease, null);
    }

    private static string ThumbnailKey(string url, int bucket) => "thumbnail:" + bucket + ":" + url;

    private string? SourceVersion(string url, ImageFetchRequest request, IImageFetcher fetcher)
    {
        if (!_thumbnails || request.Uri is not { } uri) return null;
        try
        {
            if (fetcher is FileFetcher)
            {
                var path = FileFetcher.ResolveAllowedPath(uri.LocalPath, request.Policy.AllowedFileRoots);
                var info = path is null ? null : new FileInfo(path);
                return info is { Exists: true } ? $"file:{info.Length}:{info.LastWriteTimeUtc.Ticks}" : null;
            }
            if (fetcher.IsRemote && Disk!.TryGetEntry(url, out var entry) && Disk.IsFresh(entry))
            {
                return $"remote:{entry.Size}:{entry.ETag}:{entry.LastModified?.UtcTicks}";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return null;
    }

    private async Task<CoreResult?> TryLoadThumbnailAsync(string url, int bucket, ImageFetchRequest request, IImageFetcher fetcher)
    {
        if (SourceVersion(url, request, fetcher) is not { } version) return null;
        var hit = await Disk!.TryReadAsync(ThumbnailKey(url, bucket), _lifetime.Token).ConfigureAwait(false);
        if (hit is null || hit.Entry.SourceVersion != version || hit.Entry.PixelWidth <= 0 || hit.Entry.PixelHeight <= 0) return null;
        var bitmap = ImageDecoder.Decode(hit.Data, 0);
        if (bitmap is null)
        {
            await Disk.RemoveAsync(ThumbnailKey(url, bucket)).ConfigureAwait(false);
            return null;
        }
        Interlocked.Increment(ref _thumbnailHits);
        var natural = new PixelSize(hit.Entry.PixelWidth, hit.Entry.PixelHeight);
        return new CoreResult(ImageLoadStatus.Loaded, Memory.Add(url, bucket, new BitmapMarkdownImage(bitmap), bitmap.Size, natural), null);
    }

    private async Task WriteThumbnailAsync(string url, int bucket, ImageLease lease, PixelSize natural, string version)
    {
        try
        {
            if (lease.Image.Bitmap is not { } bitmap) return;
            var data = _thumbnailEncoder is { } encoder ? encoder.Encode(bitmap) : PngCodec.Encode(bitmap);
            if (data is { Length: > 0 })
            {
                var entry = new ImageDiskCacheEntry { SourceVersion = version, PixelWidth = natural.Width, PixelHeight = natural.Height };
                await Disk!.WriteAsync(ThumbnailKey(url, bucket), data, entry, _lifetime.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) { }
        finally { lease.Dispose(); }
    }

    private Task<BytesResult> GetBytesAsync(ImageFetchRequest request, IImageFetcher fetcher)
    {
        var url = request.Url;
        lock (_gate)
        {
            if (_bytesInflight.TryGetValue(url, out var existing)) return existing;
            var task = Task.Run(async () =>
            {
                try { return await FetchBytesAsync(request, fetcher).ConfigureAwait(false); }
                catch (OperationCanceledException) { return BytesResult.Fail(ImageFetchStatus.Failed, "canceled"); }
                finally { lock (_gate) _bytesInflight.Remove(url); }
            });
            _bytesInflight[url] = task;
            return task;
        }
    }

    private async Task<BytesResult> FetchBytesAsync(ImageFetchRequest request, IImageFetcher fetcher)
    {
        var url = request.Url;
        var token = _lifetime.Token;
        var disk = fetcher.IsRemote ? Disk : null;
        ImageDiskCacheHit? hit = null;
        if (disk is not null)
        {
            hit = await disk.TryReadAsync(url, token).ConfigureAwait(false);
            if (hit is not null && disk.IsFresh(hit.Entry))
            {
                Interlocked.Increment(ref _diskHits);
                return BytesResult.FromDisk(hit);
            }
            if (hit is not null)
            {
                Interlocked.Increment(ref _revalidations);
                if (hit.Entry.HasValidators)
                {
                    request = request with { IfNoneMatch = hit.Entry.ETag, IfModifiedSince = hit.Entry.LastModified };
                }
            }
        }
        if (fetcher.IsRemote) Interlocked.Increment(ref _networkRequests);
        var result = await fetcher.FetchAsync(request, token).ConfigureAwait(false);
        switch (result.Status)
        {
            case ImageFetchStatus.NotModified when hit is not null && disk is not null:
                Interlocked.Increment(ref _notModified);
                if (result.Cache.NoStore) await disk.RemoveAsync(url).ConfigureAwait(false);
                else { disk.Refresh(hit.Entry, result.Cache); await disk.UpdateAsync(hit.Entry, token).ConfigureAwait(false); }
                return BytesResult.FromDisk(hit);
            case ImageFetchStatus.NotModified:
                return BytesResult.Fail(ImageFetchStatus.Failed, "unexpected 304");
            case ImageFetchStatus.Ok:
                var data = result.Data!;
                var format = ImageDecoder.Sniff(data, result.ContentType);
                PixelSize? size = ImageDecoder.TryReadSize(data, format, out var parsed) ? parsed : null;
                if (disk is not null)
                {
                    var entry = format is ImageFormat.Unknown or ImageFormat.Svg ? null : disk.CreateEntry(result, size ?? default);
                    if (entry is null)
                    {
                        if (hit is not null || result.Cache.NoStore) await disk.RemoveAsync(url).ConfigureAwait(false);
                    }
                    else
                    {
                        await disk.WriteAsync(url, data, entry, token).ConfigureAwait(false);
                    }
                }
                return new BytesResult(ImageFetchStatus.Ok, data, format, size, null);
            case ImageFetchStatus.Blocked:
                return BytesResult.Fail(ImageFetchStatus.Blocked, result.Error ?? "blocked");
            default:
                if (hit is not null && !hit.Entry.MustRevalidate) return BytesResult.FromDisk(hit);
                return BytesResult.Fail(ImageFetchStatus.Failed, result.Error ?? "failed");
        }
    }

    internal static bool TryNormalize(string raw, out string normalized, out Uri? uri, out string scheme)
    {
        normalized = "";
        uri = null;
        scheme = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            normalized = trimmed;
            scheme = "data";
            return true;
        }
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed)) return false;
        scheme = parsed.Scheme.ToLowerInvariant();
        normalized = parsed.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Fragment, UriFormat.UriEscaped);
        uri = new Uri(normalized, UriKind.Absolute);
        return true;
    }

    private static bool TryReadDataUriSize(string url, out PixelSize size)
    {
        size = default;
        var comma = url.IndexOf(',');
        if (comma < 0 || !url.AsSpan(0, comma).EndsWith(";base64", StringComparison.OrdinalIgnoreCase)) return false;
        var length = Math.Min(url.Length - comma - 1, 64 * 1024 / 3 * 4);
        length -= length % 4;
        var buffer = new byte[length / 4 * 3];
        if (!Convert.TryFromBase64Chars(url.AsSpan(comma + 1, length), buffer, out var written)) return false;
        var head = buffer.AsSpan(0, written);
        return ImageDecoder.TryReadSize(head, ImageDecoder.Sniff(head, null), out size);
    }

    private sealed class InFlight
    {
        public TaskCompletionSource<CoreResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Waiters { get; set; }
        public bool Done { get; set; }
        public ImageLease? Master { get; set; }
    }

    private sealed record CoreResult(ImageLoadStatus Status, ImageLease? Master, string? Reason);

    private sealed record BytesResult(ImageFetchStatus Status, byte[]? Data, ImageFormat Format, PixelSize? NaturalSize, string? Reason)
    {
        public static BytesResult Fail(ImageFetchStatus status, string reason) => new(status, null, ImageFormat.Unknown, null, reason);

        public static BytesResult FromDisk(ImageDiskCacheHit hit)
        {
            var format = ImageDecoder.Sniff(hit.Data, hit.Entry.ContentType);
            PixelSize? size = hit.Entry.PixelWidth > 0 && hit.Entry.PixelHeight > 0
                ? new PixelSize(hit.Entry.PixelWidth, hit.Entry.PixelHeight)
                : ImageDecoder.TryReadSize(hit.Data, format, out var parsed) ? parsed : null;
            return new BytesResult(ImageFetchStatus.Ok, hit.Data, format, size, null);
        }
    }
}
