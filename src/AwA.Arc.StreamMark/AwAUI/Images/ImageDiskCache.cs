using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AwAUI;

namespace StreamMark.AwAUI.Images;

public sealed class ImageDiskCacheEntry
{
    public int Version { get; set; } = 1;
    public string Url { get; set; } = "";
    public string? ETag { get; set; }
    public DateTimeOffset? LastModified { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public double FreshnessSeconds { get; set; }
    public bool MustRevalidate { get; set; }
    public string? ContentType { get; set; }
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public DateTime LastAccessUtc { get; set; }
    public long Size { get; set; }
    public string? SourceVersion { get; set; }

    [JsonIgnore]
    public bool HasValidators => !string.IsNullOrEmpty(ETag) || LastModified is not null;
}

public sealed record ImageDiskCacheHit(ImageDiskCacheEntry Entry, byte[] Data);

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(ImageDiskCacheEntry))]
internal sealed partial class ImageCacheJsonContext : JsonSerializerContext;

public sealed class ImageDiskCache
{
    public const long DefaultMaxBytes = 512L * 1024 * 1024;
    public static readonly TimeSpan DefaultFreshness = TimeSpan.FromDays(7);

    private readonly TimeProvider _time;
    private readonly Lock _trimGate = new();
    private Task _trimTask = Task.CompletedTask;
    private bool _trimRunning;
    private bool _trimAgain;
    private long _approxBytes;

    public ImageDiskCache(string directory, long maxBytes = DefaultMaxBytes, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        DirectoryPath = Path.GetFullPath(directory);
        MaxBytes = maxBytes;
        _time = timeProvider ?? TimeProvider.System;
        try { Directory.CreateDirectory(DirectoryPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        ScheduleTrim(force: true);
    }

    public string DirectoryPath { get; }
    public long MaxBytes { get; }

    public static string HashKey(string url) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))).ToLowerInvariant();
    public bool IsFresh(ImageDiskCacheEntry entry) => _time.GetUtcNow().UtcDateTime < entry.ExpiresUtc;

    public bool TryGetEntry(string url, out ImageDiskCacheEntry entry)
    {
        entry = null!;
        var (_, jsonPath) = PathsFor(url);
        var meta = ReadMetadata(jsonPath, url);
        if (meta is null) return false;
        entry = meta;
        return true;
    }

    public async Task<ImageDiskCacheHit?> TryReadAsync(string url, CancellationToken cancellationToken = default)
    {
        var (binPath, jsonPath) = PathsFor(url);
        var meta = ReadMetadata(jsonPath, url);
        if (meta is null) return null;
        byte[]? data = null;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                data = await File.ReadAllBytesAsync(binPath, cancellationToken).ConfigureAwait(false);
                break;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                TryDelete(jsonPath);
                return null;
            }
            catch (IOException) when (attempt < 3)
            {
                await Task.Delay(15 * (attempt + 1), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
        if (data.LongLength != meta.Size) return null;
        meta.LastAccessUtc = _time.GetUtcNow().UtcDateTime;
        await WriteMetadataAsync(jsonPath, meta, cancellationToken).ConfigureAwait(false);
        return new ImageDiskCacheHit(meta, data);
    }

    public async Task WriteAsync(string url, byte[] data, ImageDiskCacheEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(entry);
        var (binPath, jsonPath) = PathsFor(url);
        entry.Url = url;
        entry.Size = data.LongLength;
        entry.LastAccessUtc = _time.GetUtcNow().UtcDateTime;
        if (!await WriteAtomicAsync(binPath, data, cancellationToken).ConfigureAwait(false)) return;
        if (!await WriteMetadataAsync(jsonPath, entry, cancellationToken).ConfigureAwait(false))
        {
            TryDelete(binPath);
            return;
        }
        if (Interlocked.Add(ref _approxBytes, data.LongLength + 512) > MaxBytes)
        {
            ScheduleTrim(force: false);
        }
    }

    public Task UpdateAsync(ImageDiskCacheEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var (_, jsonPath) = PathsFor(entry.Url);
        return WriteMetadataAsync(jsonPath, entry, cancellationToken);
    }

    public Task RemoveAsync(string url)
    {
        var (binPath, jsonPath) = PathsFor(url);
        TryDelete(jsonPath);
        TryDelete(binPath);
        return Task.CompletedTask;
    }

    public Task ClearAsync() => Task.Run(() =>
    {
        foreach (var file in EnumerateOwnFiles()) TryDelete(file.FullName);
        Interlocked.Exchange(ref _approxBytes, 0);
    });

    public Task<long> GetSizeAsync() => Task.Run(() =>
    {
        long total = 0;
        foreach (var file in EnumerateOwnFiles())
        {
            try { total += file.Length; }
            catch (IOException) { }
        }
        return total;
    });

    public Task TrimAsync()
    {
        ScheduleTrim(force: true);
        return WhenIdleAsync();
    }

    internal Task WhenIdleAsync()
    {
        lock (_trimGate) return _trimTask;
    }

    internal ImageDiskCacheEntry? CreateEntry(ImageFetchResult result, PixelSize pixelSize)
    {
        var cache = result.Cache;
        if (cache.NoStore) return null;
        var now = _time.GetUtcNow();
        var freshness = cache.ExplicitFreshness(now) ?? DefaultFreshness;
        return new ImageDiskCacheEntry
        {
            ETag = cache.ETag,
            LastModified = cache.LastModified,
            ExpiresUtc = (now + freshness).UtcDateTime,
            FreshnessSeconds = freshness.TotalSeconds,
            MustRevalidate = cache.MustRevalidate,
            ContentType = result.ContentType,
            PixelWidth = pixelSize.Width,
            PixelHeight = pixelSize.Height,
        };
    }

    internal void Refresh(ImageDiskCacheEntry entry, ImageCacheHeaders headers)
    {
        var now = _time.GetUtcNow();
        var freshness = headers.ExplicitFreshness(now) ?? TimeSpan.FromSeconds(entry.FreshnessSeconds);
        entry.ExpiresUtc = (now + freshness).UtcDateTime;
        entry.FreshnessSeconds = freshness.TotalSeconds;
        if (!string.IsNullOrEmpty(headers.ETag)) entry.ETag = headers.ETag;
        if (headers.LastModified is { } lastModified) entry.LastModified = lastModified;
        if (headers.MustRevalidate) entry.MustRevalidate = true;
        entry.LastAccessUtc = now.UtcDateTime;
    }

    private (string Bin, string Json) PathsFor(string url)
    {
        var hash = HashKey(url);
        return (Path.Combine(DirectoryPath, hash + ".bin"), Path.Combine(DirectoryPath, hash + ".json"));
    }

    private static ImageDiskCacheEntry? ReadMetadata(string jsonPath, string? expectedUrl)
    {
        byte[] bytes;
        for (var attempt = 0; ; attempt++)
        {
            try { bytes = File.ReadAllBytes(jsonPath); break; }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
            catch (IOException) when (attempt < 3) { Thread.Sleep(10 * (attempt + 1)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
        ImageDiskCacheEntry? meta = null;
        try { meta = JsonSerializer.Deserialize(bytes, ImageCacheJsonContext.Default.ImageDiskCacheEntry); }
        catch (JsonException) { }
        if (meta is null || meta.Version != 1 || (expectedUrl is not null && meta.Url != expectedUrl))
        {
            TryDelete(jsonPath);
            TryDelete(Path.ChangeExtension(jsonPath, ".bin"));
            return null;
        }
        return meta;
    }

    private static Task<bool> WriteMetadataAsync(string jsonPath, ImageDiskCacheEntry entry, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(entry, ImageCacheJsonContext.Default.ImageDiskCacheEntry);
        return WriteAtomicAsync(jsonPath, bytes, cancellationToken);
    }

    private static async Task<bool> WriteAtomicAsync(string path, byte[] data, CancellationToken cancellationToken)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temp, data, cancellationToken).ConfigureAwait(false);
            for (var attempt = 0; ; attempt++)
            {
                try { File.Move(temp, path, overwrite: true); return true; }
                catch (IOException) when (attempt < 4) { await Task.Delay(15 * (attempt + 1), cancellationToken).ConfigureAwait(false); }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            TryDelete(temp);
            return false;
        }
    }

    private void ScheduleTrim(bool force)
    {
        lock (_trimGate)
        {
            if (_trimRunning) { _trimAgain = true; return; }
            if (!force && Interlocked.Read(ref _approxBytes) <= MaxBytes) return;
            _trimRunning = true;
            _trimTask = Task.Run(TrimLoopAsync);
        }
    }

    private Task TrimLoopAsync()
    {
        while (true)
        {
            try { TrimCore(); }
            catch (Exception) { }
            lock (_trimGate)
            {
                if (!_trimAgain) { _trimRunning = false; return Task.CompletedTask; }
                _trimAgain = false;
            }
        }
    }

    private void TrimCore()
    {
        if (!Directory.Exists(DirectoryPath))
        {
            Interlocked.Exchange(ref _approxBytes, 0);
            return;
        }
        var realNow = DateTime.UtcNow;
        var live = new List<(string Json, string Bin, DateTime LastAccess, long Bytes)>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var json in Directory.EnumerateFiles(DirectoryPath, "*.json"))
        {
            var meta = ReadMetadata(json, expectedUrl: null);
            if (meta is null) continue;
            var bin = Path.ChangeExtension(json, ".bin");
            var binInfo = new FileInfo(bin);
            if (!binInfo.Exists) { TryDelete(json); continue; }
            long bytes;
            try { bytes = binInfo.Length + new FileInfo(json).Length; }
            catch (IOException) { continue; }
            known.Add(Path.GetFileNameWithoutExtension(json));
            live.Add((json, bin, meta.LastAccessUtc, bytes));
            total += bytes;
        }
        foreach (var file in new DirectoryInfo(DirectoryPath).EnumerateFiles())
        {
            try
            {
                var age = realNow - file.LastWriteTimeUtc;
                if (file.Name.EndsWith(".tmp", StringComparison.Ordinal) && age > TimeSpan.FromMinutes(10)) TryDelete(file.FullName);
                else if (file.Extension == ".bin" && !known.Contains(Path.GetFileNameWithoutExtension(file.Name)) && age > TimeSpan.FromMinutes(1)) TryDelete(file.FullName);
            }
            catch (IOException) { }
        }
        if (total > MaxBytes)
        {
            live.Sort((a, b) => a.LastAccess.CompareTo(b.LastAccess));
            foreach (var item in live)
            {
                if (total <= MaxBytes) break;
                TryDelete(item.Json);
                TryDelete(item.Bin);
                total -= item.Bytes;
            }
        }
        Interlocked.Exchange(ref _approxBytes, total);
    }

    private IEnumerable<FileInfo> EnumerateOwnFiles()
    {
        if (!Directory.Exists(DirectoryPath)) yield break;
        foreach (var file in new DirectoryInfo(DirectoryPath).EnumerateFiles())
        {
            if (file.Extension is ".bin" or ".json" || file.Name.EndsWith(".tmp", StringComparison.Ordinal)) yield return file;
        }
    }

    private static void TryDelete(string path)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try { File.Delete(path); return; }
            catch (IOException) { Thread.Sleep(10); }
            catch (UnauthorizedAccessException) { return; }
        }
    }
}
