namespace StreamMark.AwAUI.Images;

/// <summary>按协议获取图片原始字节。实现必须线程安全。</summary>
public interface IImageFetcher
{
    bool CanFetch(string scheme);
    bool IsRemote { get; }
    Task<ImageFetchResult> FetchAsync(ImageFetchRequest request, CancellationToken cancellationToken);
}

public sealed record ImageFetchRequest
{
    public required string Url { get; init; }
    public Uri? Uri { get; init; }
    public required ImagePolicy Policy { get; init; }
    public string? IfNoneMatch { get; init; }
    public DateTimeOffset? IfModifiedSince { get; init; }
}

public enum ImageFetchStatus
{
    Ok,
    NotModified,
    Failed,
    Blocked,
}

public sealed record ImageCacheHeaders
{
    public static ImageCacheHeaders None { get; } = new();

    public string? ETag { get; init; }
    public DateTimeOffset? LastModified { get; init; }
    public TimeSpan? MaxAge { get; init; }
    public bool NoStore { get; init; }
    public bool NoCache { get; init; }
    public bool MustRevalidate { get; init; }
    public DateTimeOffset? Expires { get; init; }
    public bool ExpiresInvalid { get; init; }
    public DateTimeOffset? Date { get; init; }
    public TimeSpan? Age { get; init; }

    public TimeSpan? ExplicitFreshness(DateTimeOffset now)
    {
        if (NoCache)
        {
            return TimeSpan.Zero;
        }
        TimeSpan? lifetime = null;
        if (MaxAge is { } maxAge)
        {
            lifetime = maxAge;
        }
        else if (Expires is { } expires)
        {
            lifetime = expires - (Date ?? now);
        }
        else if (ExpiresInvalid)
        {
            lifetime = TimeSpan.Zero;
        }
        if (lifetime is { } value)
        {
            value -= Age ?? TimeSpan.Zero;
            return value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }
        return null;
    }
}

public sealed class ImageFetchResult
{
    private ImageFetchResult(ImageFetchStatus status) => Status = status;

    public ImageFetchStatus Status { get; }
    public byte[]? Data { get; private init; }
    public string? ContentType { get; private init; }
    public ImageCacheHeaders Cache { get; private init; } = ImageCacheHeaders.None;
    public string? Error { get; private init; }

    public static ImageFetchResult Ok(byte[] data, string? contentType, ImageCacheHeaders? cache = null) =>
        new(ImageFetchStatus.Ok) { Data = data, ContentType = contentType, Cache = cache ?? ImageCacheHeaders.None };

    public static ImageFetchResult NotModified(ImageCacheHeaders? cache = null) =>
        new(ImageFetchStatus.NotModified) { Cache = cache ?? ImageCacheHeaders.None };

    public static ImageFetchResult Failed(string error) => new(ImageFetchStatus.Failed) { Error = error };

    public static ImageFetchResult Blocked(string reason) => new(ImageFetchStatus.Blocked) { Error = reason };
}
