using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Images;

namespace StreamMark.AwAUI.Rendering;

/// <summary>一个视图中一张图片的加载状态与缓存句柄。</summary>
internal sealed class ImageSlot : IDisposable
{
    private readonly Action _changed;
    private readonly Func<UIRoot?> _getRoot;
    private ImagePipeline? _pipeline;
    private ImageLease? _lease;
    private int _bucket = -1;
    private int _generation;

    public ImageSlot(Action changed, Func<UIRoot?> getRoot)
    {
        _changed = changed;
        _getRoot = getRoot;
    }

    public string Url { get; private set; } = "";
    public ImageLoadStatus? Status { get; private set; }
    public string? Host { get; private set; }
    public string? Reason { get; private set; }
    public PixelSize? PixelSize { get; private set; }
    public IMarkdownImage? Image => _lease?.Image;
    internal ImagePipeline? Pipeline => _pipeline;
    internal bool IsDownscaled => _lease is { } lease && lease.DecodedSize.Width < lease.PixelSize.Width;
    internal ImageLease? AcquireLease() => _lease?.AddRef();
    public bool IsLoading => Status is null && Url.Length > 0;

    public void Ensure(ImagePipeline pipeline, string url, int decodeWidth)
    {
        var bucket = ImagePipeline.GetDecodeBucket(decodeWidth);
        if (ReferenceEquals(pipeline, _pipeline) && url == Url
            && ((Status is not null && Status != ImageLoadStatus.Loaded) || (bucket <= _bucket && _lease is not null) || (IsLoading && bucket == _bucket)))
        {
            return;
        }
        Release();
        _pipeline = pipeline;
        Url = url;
        _bucket = bucket;
        Status = null;
        Host = null;
        Reason = null;
        if (pipeline.TryGetCached(url, decodeWidth) is { } cached)
        {
            _lease = cached;
            Status = ImageLoadStatus.Loaded;
            PixelSize = cached.PixelSize;
            return;
        }
        PixelSize = pipeline.TryGetPixelSize(url, out var size) ? size : null;
        Load(decodeWidth);
    }

    private async void Load(int decodeWidth)
    {
        var generation = ++_generation;
        var pipeline = _pipeline!;
        var url = Url;
        ImageLoadResult result;
        try
        {
            result = await pipeline.LoadAsync(url, decodeWidth).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            result = ImageLoadResult.Failed(ex.Message);
        }
        StreamUiDispatch.Post(_getRoot(), () =>
        {
            if (generation != _generation)
            {
                result.Dispose();
                return;
            }
            Status = result.Status;
            Host = result.Host;
            Reason = result.Reason;
            if (result.Lease is { } lease)
            {
                _lease?.Dispose();
                _lease = lease;
                PixelSize = lease.PixelSize;
            }
            _changed();
        });
    }

    public void Retry()
    {
        if (_pipeline is null) return;
        _pipeline.ForgetFailure(Url);
        Status = null;
        Load(_bucket);
        _changed();
    }

    public void ForceReload()
    {
        if (_pipeline is null || Url.Length == 0) return;
        _pipeline.ForgetFailure(Url);
        Release();
        Status = null;
        Host = null;
        Reason = null;
        PixelSize = _pipeline.TryGetPixelSize(Url, out var size) ? size : null;
        Load(_bucket);
        _changed();
    }

    public void Approve()
    {
        if (_pipeline is null || Host is null) return;
        _pipeline.Approve(Host);
        Status = null;
        Load(_bucket);
        _changed();
    }

    private void Release()
    {
        _generation++;
        _lease?.Dispose();
        _lease = null;
    }

    public void Dispose()
    {
        Release();
        _pipeline = null;
        Url = "";
        Status = null;
    }
}
