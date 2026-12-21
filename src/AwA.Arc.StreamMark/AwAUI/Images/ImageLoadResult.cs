using AwAUI;

namespace StreamMark.AwAUI.Images;

public enum ImageLoadStatus
{
    Loaded,
    Failed,
    NeedsConsent,
    Blocked,
}

public sealed class ImageLoadResult : IDisposable
{
    private ImageLoadResult(ImageLoadStatus status, ImageLease? lease, string? reason, string? host)
    {
        Status = status;
        Lease = lease;
        Reason = reason;
        Host = host;
    }

    public ImageLoadStatus Status { get; }
    public ImageLease? Lease { get; }
    public PixelSize PixelSize => Lease?.PixelSize ?? default;
    public string? Reason { get; }
    public string? Host { get; }

    public static ImageLoadResult Loaded(ImageLease lease) => new(ImageLoadStatus.Loaded, lease ?? throw new ArgumentNullException(nameof(lease)), null, null);
    public static ImageLoadResult Failed(string reason) => new(ImageLoadStatus.Failed, null, reason, null);
    public static ImageLoadResult NeedsConsent(string host) => new(ImageLoadStatus.NeedsConsent, null, null, host);
    public static ImageLoadResult Blocked(string reason) => new(ImageLoadStatus.Blocked, null, reason, null);

    public void Dispose() => Lease?.Dispose();

    public override string ToString() => Status switch
    {
        ImageLoadStatus.Loaded => $"Loaded {PixelSize}",
        ImageLoadStatus.NeedsConsent => $"NeedsConsent {Host}",
        _ => $"{Status} {Reason}",
    };
}
