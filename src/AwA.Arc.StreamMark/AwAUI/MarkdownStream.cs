using System.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Pacing;
using StreamMark.Core.Parsing;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI;

/// <summary>
/// 一条流式回答：把网络分片经 <see cref="StreamPacer"/> 平滑后送入 <see cref="StreamingDocument"/>，
/// 并记录每批文本的显示时间供渐显动画使用。<see cref="Push"/> / <see cref="Complete"/> 可在任意线程调用。
/// </summary>
public sealed class MarkdownStream : IDisposable
{
    private readonly StreamPacer _pacer;
    private readonly bool _smooth;
    private readonly Lock _ingressLock = new();
    private readonly StringBuilder _ingress = new();
    private TimeSpan _ingressTime;
    private bool _completeQueued;
    private bool _tickScheduledLocked;
    private int _ingressPosted;

    private bool _completeRequested;
    private WeakReference<UIRoot>? _frameSource;
    private IDisposable? _clockTick;
    private CancellationTokenSource? _fallbackCts;
    private bool _tickScheduled;

    public MarkdownStream(
        StreamPacerOptions? pacing = null,
        bool smooth = true,
        TimeSpan? fadeDuration = null,
        MarkdownProfile? profile = null,
        StreamRevealOptions? reveal = null)
    {
        var effectiveReveal = reveal ?? (fadeDuration is { } fd
            ? (fd > TimeSpan.Zero ? StreamRevealOptions.DefaultFade with { Duration = fd } : StreamRevealOptions.None)
            : StreamRevealOptions.DefaultFade);
        var effectivePacing = effectiveReveal.ApplyToPacer(pacing);
        _pacer = new StreamPacer(effectivePacing);
        _smooth = smooth;
        Document = new StreamingDocument(profile);
        State = new StreamingState(effectiveReveal);
    }

    public StreamingDocument Document { get; }
    public StreamingState State { get; }

    public StreamRevealOptions RevealOptions
    {
        get => State.RevealOptions;
        set => State.SetRevealOptions(value);
    }

    public bool ShowCaret
    {
        get => State.ShowCaret;
        set => State.SetShowCaret(value);
    }

    public event Action? Completed;

    internal void SetFrameSource(UIRoot? root)
    {
        if (root is null) return;
        if (_frameSource is null || !_frameSource.TryGetTarget(out var current) || !ReferenceEquals(current, root))
        {
            _frameSource = new WeakReference<UIRoot>(root);
        }
    }

    private UIRoot? TryGetRoot() => _frameSource is not null && _frameSource.TryGetTarget(out var r) ? r : null;

    public void Push(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        bool shouldPost;
        lock (_ingressLock)
        {
            if (_completeQueued) return;
            _ingress.Append(text);
            _ingressTime = StreamClock.Now;
            shouldPost = !(_smooth && _tickScheduledLocked);
        }
        if (shouldPost && Interlocked.Exchange(ref _ingressPosted, 1) == 0)
        {
            StreamUiDispatch.Post(TryGetRoot(), OnDrainPosted);
        }
    }

    public void Complete()
    {
        lock (_ingressLock)
        {
            if (_completeQueued) return;
            _completeQueued = true;
        }
        if (Interlocked.Exchange(ref _ingressPosted, 1) == 0)
        {
            StreamUiDispatch.Post(TryGetRoot(), OnDrainPosted);
        }
    }

    public void Flush() => StreamUiDispatch.Post(TryGetRoot(), () =>
    {
        DrainIngress(fromScheduledTick: false);
        var text = _pacer.Flush(StreamClock.Now);
        if (text.Length > 0) Document.Append(text);
        if (_completeRequested && _pacer.IsDrained) Finish();
    });

    private void OnDrainPosted() => DrainIngress(fromScheduledTick: false);

    private void DrainIngress(bool fromScheduledTick)
    {
        string? text;
        TimeSpan now;
        bool complete;
        lock (_ingressLock)
        {
            if (fromScheduledTick) _tickScheduledLocked = false;
            Volatile.Write(ref _ingressPosted, 0);
            if (_ingress.Length > 0)
            {
                text = _ingress.ToString();
                _ingress.Clear();
                if (_ingress.Capacity > 64 * 1024) _ingress.Capacity = 4096;
            }
            else
            {
                text = null;
            }
            now = _ingressTime;
            complete = _completeQueued && !_completeRequested;
        }

        if (text is not null && !_completeRequested)
        {
            State.IsActive = true;
            if (!_smooth)
            {
                Document.Append(text);
                State.RecordReveal(text.Length, now, _pacer.EffectiveRate);
            }
            else
            {
                var idle = !_tickScheduled && !fromScheduledTick;
                _pacer.Push(text, now);
                if (idle) Tick();
            }
        }

        if (complete)
        {
            _completeRequested = true;
            _pacer.Finish(StreamClock.Now);
            if (!fromScheduledTick)
            {
                if (!_smooth || _pacer.IsDrained) Finish();
                else ScheduleTick();
            }
        }
    }

    private void Tick()
    {
        var now = StreamClock.Now;
        var text = _pacer.Tick(now);
        if (text.Length > 0)
        {
            Document.Append(text);
            State.RecordReveal(text.Length, now, _pacer.EffectiveRate);
        }
        if (_pacer.Backlog > 0) ScheduleTick();
        else if (_completeRequested) Finish();
        else StopTimers();
    }

    private void ScheduleTick()
    {
        if (_tickScheduled) return;
        _tickScheduled = true;
        lock (_ingressLock) _tickScheduledLocked = true;

        var root = TryGetRoot();
        if (root?.Clock is { } clock)
        {
            _clockTick?.Dispose();
            _clockTick = clock.Schedule(TimeSpan.FromMilliseconds(16), RunScheduled);
        }
        else
        {
            _fallbackCts?.Cancel();
            _fallbackCts?.Dispose();
            var cts = new CancellationTokenSource();
            _fallbackCts = cts;
            _ = RunFallbackTickAsync(cts.Token);
        }
    }

    private async Task RunFallbackTickAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(16, token).ConfigureAwait(false);
            if (!token.IsCancellationRequested)
            {
                StreamUiDispatch.Post(TryGetRoot(), RunScheduled);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void RunScheduled()
    {
        if (!_tickScheduled) return;
        _tickScheduled = false;
        _clockTick = null;
        DrainIngress(fromScheduledTick: true);
        Tick();
    }

    private void Finish()
    {
        StopTimers();
        _tickScheduled = false;
        lock (_ingressLock) _tickScheduledLocked = false;
        Document.Complete();
        State.IsActive = false;
        Completed?.Invoke();
    }

    private void StopTimers()
    {
        _clockTick?.Dispose();
        _clockTick = null;
        var cts = Interlocked.Exchange(ref _fallbackCts, null);
        if (cts is not null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    public void Dispose() => StopTimers();
}
