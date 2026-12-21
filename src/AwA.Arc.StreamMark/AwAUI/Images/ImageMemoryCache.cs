using AwAUI;

namespace StreamMark.AwAUI.Images;

/// <summary>已解码图片的引用计数句柄。线程安全。</summary>
public sealed class ImageLease : IDisposable
{
    private readonly ImageMemoryCache.Entry _entry;
    private int _disposed;

    internal ImageLease(ImageMemoryCache.Entry entry) => _entry = entry;

    public IMarkdownImage Image => _entry.Image;
    public PixelSize PixelSize => _entry.NaturalSize;
    public PixelSize DecodedSize => _entry.DecodedSize;
    public string Url => _entry.Url;

    public void Evict() => _entry.Owner.Evict(_entry);

    public ImageLease AddRef()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _entry.Owner.AddRef(_entry);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _entry.Owner.Release(_entry);
        }
    }
}

/// <summary>已解码图片的内存 LRU 缓存（默认 96MB 预算 + 5 分钟负缓存）。线程安全。</summary>
public sealed class ImageMemoryCache : IDisposable
{
    public const long DefaultByteBudget = 96L * 1024 * 1024;
    private const int MaxRememberedSizes = 8192;
    private const int MaxRememberedFailures = 4096;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, List<Entry>> _byUrl = new(StringComparer.Ordinal);
    private readonly LinkedList<Entry> _lru = new();
    private readonly Dictionary<string, PixelSize> _sizes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Reason, DateTimeOffset Until)> _failures = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;
    private long _bytes;
    private bool _disposed;

    public ImageMemoryCache(long byteBudget = DefaultByteBudget, TimeSpan? negativeCacheDuration = null, TimeProvider? timeProvider = null)
    {
        ByteBudget = byteBudget;
        NegativeCacheDuration = negativeCacheDuration ?? TimeSpan.FromMinutes(5);
        _time = timeProvider ?? TimeProvider.System;
    }

    public long ByteBudget { get; }
    public TimeSpan NegativeCacheDuration { get; }

    public long CurrentBytes
    {
        get { lock (_gate) return _bytes; }
    }

    public int Count
    {
        get { lock (_gate) return _lru.Count; }
    }

    public ImageLease? TryAcquire(string url, int bucket)
    {
        lock (_gate)
        {
            if (!_byUrl.TryGetValue(url, out var entries))
            {
                return null;
            }
            Entry? best = null;
            foreach (var entry in entries)
            {
                if (entry.Bucket == bucket)
                {
                    best = entry;
                    break;
                }
                if (bucket > 0 && (entry.Bucket == 0 || entry.Bucket > bucket))
                {
                    if (best is null || Rank(entry) < Rank(best))
                    {
                        best = entry;
                    }
                }
            }
            if (best is null)
            {
                return null;
            }
            Touch(best);
            best.Refs++;
            return new ImageLease(best);
        }

        static int Rank(Entry e) => e.Bucket == 0 ? int.MaxValue : e.Bucket;
    }

    public ImageLease Add(string url, int bucket, IMarkdownImage image, PixelSize decodedSize, PixelSize naturalSize)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(image);
        IDisposable? duplicate = null;
        List<IDisposable>? evicted;
        ImageLease lease;
        lock (_gate)
        {
            RememberSize(url, naturalSize);
            _failures.Remove(url);
            if (!_byUrl.TryGetValue(url, out var entries))
            {
                entries = new List<Entry>(1);
                _byUrl[url] = entries;
            }
            var existing = entries.Find(e => e.Bucket == bucket);
            if (existing is not null)
            {
                if (!ReferenceEquals(existing.Image, image))
                {
                    duplicate = image;
                }
                Touch(existing);
                existing.Refs++;
                lease = new ImageLease(existing);
            }
            else
            {
                var entry = new Entry(this, url, bucket, image, decodedSize, naturalSize);
                entry.Node = _lru.AddFirst(entry);
                entries.Add(entry);
                _bytes += entry.Bytes;
                entry.Refs = 1;
                lease = new ImageLease(entry);
            }
            evicted = TrimLocked();
            if (_disposed)
            {
                evicted = RemoveAllLocked(evicted);
            }
        }
        duplicate?.Dispose();
        DisposeAll(evicted);
        return lease;
    }

    public bool TryGetPixelSize(string url, out PixelSize size)
    {
        lock (_gate) return _sizes.TryGetValue(url, out size);
    }

    public void RememberPixelSize(string url, PixelSize size)
    {
        lock (_gate) RememberSize(url, size);
    }

    public void AddFailure(string url, string reason)
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (_failures.Count >= MaxRememberedFailures && !_failures.ContainsKey(url))
            {
                SweepExpiredFailuresLocked(now);
                if (_failures.Count >= MaxRememberedFailures)
                {
                    _failures.Clear();
                }
            }
            _failures[url] = (reason, now + NegativeCacheDuration);
        }
    }

    private void SweepExpiredFailuresLocked(DateTimeOffset now)
    {
        List<string>? expired = null;
        foreach (var (key, entry) in _failures)
        {
            if (now >= entry.Until)
            {
                (expired ??= []).Add(key);
            }
        }
        if (expired is not null)
        {
            foreach (var key in expired)
            {
                _failures.Remove(key);
            }
        }
    }

    public bool TryGetFailure(string url, out string reason)
    {
        lock (_gate)
        {
            if (_failures.TryGetValue(url, out var failure))
            {
                if (_time.GetUtcNow() < failure.Until)
                {
                    reason = failure.Reason;
                    return true;
                }
                _failures.Remove(url);
            }
        }
        reason = "";
        return false;
    }

    public void ForgetFailure(string url)
    {
        lock (_gate) _failures.Remove(url);
    }

    public void Clear()
    {
        List<IDisposable>? evicted;
        lock (_gate)
        {
            evicted = RemoveAllLocked(null);
            _failures.Clear();
            _sizes.Clear();
        }
        DisposeAll(evicted);
    }

    public void Dispose()
    {
        lock (_gate) _disposed = true;
        Clear();
    }

    internal ImageLease AddRef(Entry entry)
    {
        lock (_gate)
        {
            entry.Refs++;
            return new ImageLease(entry);
        }
    }

    internal void Evict(Entry entry)
    {
        List<IDisposable>? evicted = null;
        lock (_gate)
        {
            if (!entry.Evicted)
            {
                RemoveLocked(entry, ref evicted);
            }
        }
        DisposeAll(evicted);
    }

    internal void Release(Entry entry)
    {
        List<IDisposable>? evicted = null;
        lock (_gate)
        {
            entry.Refs--;
            if (entry.Refs > 0)
            {
                return;
            }
            if (entry.Evicted)
            {
                (evicted ??= []).Add(entry.Image);
            }
            else
            {
                evicted = TrimLocked();
            }
        }
        DisposeAll(evicted);
    }

    private List<IDisposable>? TrimLocked()
    {
        List<IDisposable>? evicted = null;
        var node = _lru.Last;
        while (_bytes > ByteBudget && node is not null)
        {
            var previous = node.Previous;
            var entry = node.Value;
            if (entry.Refs == 0)
            {
                RemoveLocked(entry, ref evicted);
            }
            node = previous;
        }
        return evicted;
    }

    private List<IDisposable>? RemoveAllLocked(List<IDisposable>? evicted)
    {
        while (_lru.Last is { } node)
        {
            RemoveLocked(node.Value, ref evicted);
        }
        return evicted;
    }

    private void RemoveLocked(Entry entry, ref List<IDisposable>? evicted)
    {
        if (entry.Node is not null)
        {
            _lru.Remove(entry.Node);
            entry.Node = null;
        }
        if (_byUrl.TryGetValue(entry.Url, out var entries))
        {
            entries.Remove(entry);
            if (entries.Count == 0)
            {
                _byUrl.Remove(entry.Url);
            }
        }
        _bytes -= entry.Bytes;
        entry.Evicted = true;
        if (entry.Refs == 0)
        {
            (evicted ??= []).Add(entry.Image);
        }
    }

    private void Touch(Entry entry)
    {
        if (entry.Node is not null && entry.Node != _lru.First)
        {
            _lru.Remove(entry.Node);
            _lru.AddFirst(entry.Node);
        }
    }

    private void RememberSize(string url, PixelSize size)
    {
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }
        if (_sizes.Count >= MaxRememberedSizes && !_sizes.ContainsKey(url))
        {
            _sizes.Clear();
        }
        _sizes[url] = size;
    }

    private static void DisposeAll(List<IDisposable>? items)
    {
        if (items is null)
        {
            return;
        }
        foreach (var item in items)
        {
            try { item.Dispose(); }
            catch (Exception) { }
        }
    }

    internal sealed class Entry(ImageMemoryCache owner, string url, int bucket, IMarkdownImage image, PixelSize decodedSize, PixelSize naturalSize)
    {
        public ImageMemoryCache Owner { get; } = owner;
        public string Url { get; } = url;
        public int Bucket { get; } = bucket;
        public IMarkdownImage Image { get; } = image;
        public PixelSize DecodedSize { get; } = decodedSize;
        public PixelSize NaturalSize { get; } = naturalSize;
        public long Bytes { get; } = image.Bitmap is null ? 64 * 1024 : Math.Max(1L, (long)decodedSize.Width * decodedSize.Height * 4);
        public int Refs { get; set; }
        public bool Evicted { get; set; }
        public LinkedListNode<Entry>? Node { get; set; }
    }
}
