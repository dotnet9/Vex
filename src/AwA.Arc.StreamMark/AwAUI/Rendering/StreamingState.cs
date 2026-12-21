namespace StreamMark.AwAUI.Rendering;

/// <summary>文档的流式显示状态：是否仍在流式输出（显示光标）、入场动效配置与最近显示的批次时间。</summary>
public sealed class StreamingState
{
    private readonly Lock _lock = new();
    private readonly Queue<(long End, TimeSpan Time)> _reveals = new();
    private long _revealed;
    private long _trimmed;
    private TimeSpan _latestRevealTime;
    private int _latestRevealCount;
    private double _effectiveCharsPerSecond = 110.0;
    private volatile bool _showCaret = true;
    private StreamRevealOptions _revealOptions;

    public StreamingState(TimeSpan fadeDuration)
        : this(fadeDuration > TimeSpan.Zero
            ? StreamRevealOptions.DefaultFade with { Duration = fadeDuration }
            : StreamRevealOptions.None)
    {
    }

    public StreamingState(StreamRevealOptions? revealOptions)
    {
        _revealOptions = revealOptions ?? StreamRevealOptions.DefaultFade;
    }

    public TimeSpan FadeDuration => EffectiveDuration;

    public StreamRevealOptions RevealOptions
    {
        get
        {
            lock (_lock) return _revealOptions;
        }
        set => SetRevealOptions(value);
    }

    public double EffectiveCharsPerSecond
    {
        get
        {
            lock (_lock) return _effectiveCharsPerSecond;
        }
    }

    internal TimeSpan EffectiveDuration
    {
        get
        {
            lock (_lock)
            {
                return _revealOptions.GetEffectiveDuration(_effectiveCharsPerSecond);
            }
        }
    }

    public bool IsActive { get; internal set; }

    public bool ShowCaret
    {
        get => _showCaret;
        init => _showCaret = value;
    }

    public bool FadeEnabled { get; init; } = true;

    internal event Action? CaretVisibilityChanged;
    internal event Action? RevealOptionsChanged;

    internal void SetShowCaret(bool value)
    {
        bool changed;
        lock (_lock)
        {
            changed = _showCaret != value;
            _showCaret = value;
        }
        if (changed) CaretVisibilityChanged?.Invoke();
    }

    internal void SetRevealOptions(StreamRevealOptions? options)
    {
        var next = options ?? StreamRevealOptions.DefaultFade;
        bool changed;
        lock (_lock)
        {
            changed = !Equals(_revealOptions, next);
            _revealOptions = next;
        }
        if (changed) RevealOptionsChanged?.Invoke();
    }

    internal void RecordReveal(int count, TimeSpan now, double charsPerSecond = 0)
    {
        if (count <= 0) return;
        lock (_lock)
        {
            if (charsPerSecond > 0 && double.IsFinite(charsPerSecond))
            {
                _effectiveCharsPerSecond = Math.Clamp(charsPerSecond, 20.0, 400.0);
            }
            _revealed += count;
            _latestRevealTime = now;
            _latestRevealCount = count;
            _reveals.Enqueue((_revealed, now));
            var keepWindow = _revealOptions.GetEffectiveDuration(_effectiveCharsPerSecond);
            if (keepWindow < TimeSpan.FromMilliseconds(250)) keepWindow = TimeSpan.FromMilliseconds(250);
            while (_reveals.Count > 0 && now - _reveals.Peek().Time > keepWindow && _reveals.Count > 1)
            {
                _trimmed = _reveals.Dequeue().End;
            }
        }
    }

    internal (long Revealed, int LatestCount, TimeSpan LatestTime, double CharsPerSecond) GetRevealSnapshot()
    {
        lock (_lock)
        {
            return (_revealed, _latestRevealCount, _latestRevealTime, _effectiveCharsPerSecond);
        }
    }

    internal void Reset()
    {
        lock (_lock)
        {
            _reveals.Clear();
            _revealed = 0;
            _trimmed = 0;
            _latestRevealTime = default;
            _latestRevealCount = 0;
        }
    }

    internal void GetFadingBatches(TimeSpan now, List<(long FromEnd, int Length, TimeSpan Time)> result)
    {
        result.Clear();
        if (!FadeEnabled) return;
        lock (_lock)
        {
            var duration = _revealOptions.GetEffectiveDuration(_effectiveCharsPerSecond);
            if (duration <= TimeSpan.Zero) return;
            var previousEnd = _trimmed;
            foreach (var (end, time) in _reveals)
            {
                if (now - time < duration)
                {
                    result.Add((_revealed - previousEnd, (int)(end - previousEnd), time));
                }
                previousEnd = end;
            }
        }
    }

    public (int Count, double OldestOpacity, double NewestOpacity) GetFadingTail(TimeSpan now)
    {
        if (!FadeEnabled) return (0, 1, 1);
        lock (_lock)
        {
            var duration = _revealOptions.GetEffectiveDuration(_effectiveCharsPerSecond);
            var d = duration.TotalMilliseconds;
            if (d <= 0) return (0, 1, 1);
            long fadingFrom = -1;
            TimeSpan oldest = default, newest = default;
            var previousEnd = _trimmed;
            foreach (var (end, time) in _reveals)
            {
                if (now - time < duration)
                {
                    if (fadingFrom < 0)
                    {
                        fadingFrom = previousEnd;
                        oldest = time;
                    }
                    newest = time;
                }
                previousEnd = end;
            }
            if (fadingFrom < 0) return (0, 1, 1);
            return ((int)(_revealed - fadingFrom),
                Math.Clamp((now - oldest).TotalMilliseconds / d, 0, 1),
                Math.Clamp((now - newest).TotalMilliseconds / d, 0, 1));
        }
    }
}
