namespace StreamMark.AwAUI.Selection;

/// <summary>
/// 跨块、跨消息的选区。只记录两个 <see cref="TextPoint"/>，与哪些视图已实例化无关，
/// 因此被虚拟化移出屏幕的块仍然在选区内，复制时从块模型取文本。
/// </summary>
internal readonly record struct SelectionChange(
    (TextPoint Start, TextPoint End)? OldRange,
    (TextPoint Start, TextPoint End)? NewRange,
    SegmentKey? HighlightKeyA,
    SegmentKey? HighlightKeyB,
    bool HighlightsRebuilt)
{
    public bool Affects(SegmentKey key)
    {
        if (HighlightsRebuilt) return true;
        if (HighlightKeyA is { } a && a == key) return true;
        if (HighlightKeyB is { } b && b == key) return true;
        if (OldRange is null && NewRange is null) return false;
        var segStart = key.At(0);
        var segEnd = key.At(int.MaxValue);
        var inOld = OldRange is { } o && !(o.End < segStart || o.Start > segEnd);
        var inNew = NewRange is { } n && !(n.End < segStart || n.Start > segEnd);
        if (inOld != inNew) return true;
        if (!inOld) return false;
        // Both old and new overlap this segment; only repaint if the boundary inside this segment actually moved
        var oldS = OldRange!.Value.Start <= segStart ? 0 : OldRange.Value.Start.Offset;
        var oldE = OldRange.Value.End >= segEnd ? int.MaxValue : OldRange.Value.End.Offset;
        var newS = NewRange!.Value.Start <= segStart ? 0 : NewRange.Value.Start.Offset;
        var newE = NewRange.Value.End >= segEnd ? int.MaxValue : NewRange.Value.End.Offset;
        return oldS != newS || oldE != newE;
    }
}

public sealed class SelectionModel
{
    private TextPoint? _anchor;
    private TextPoint? _active;

    public event Action? Changed;
    internal event Action<SelectionChange>? ScopedChanged;

    public bool IsEmpty => _anchor is null || _active is null || _anchor == _active;
    public TextPoint? Anchor => _anchor;
    public TextPoint? Active => _active;

    public (TextPoint Start, TextPoint End)? Range
    {
        get
        {
            if (IsEmpty) return null;
            var a = _anchor!.Value;
            var b = _active!.Value;
            return a <= b ? (a, b) : (b, a);
        }
    }

    public void Set(TextPoint anchor, TextPoint active)
    {
        if (_anchor == anchor && _active == active) return;
        var oldRange = Range;
        _anchor = anchor;
        _active = active;
        NotifyRangeChange(oldRange, Range);
    }

    public void Extend(TextPoint active)
    {
        var oldRange = Range;
        _anchor ??= active;
        if (_active == active) return;
        _active = active;
        NotifyRangeChange(oldRange, Range);
    }

    public void Clear()
    {
        if (_anchor is null && _active is null) return;
        var oldRange = Range;
        _anchor = null;
        _active = null;
        NotifyRangeChange(oldRange, null);
    }

    private void NotifyRangeChange((TextPoint Start, TextPoint End)? oldRange, (TextPoint Start, TextPoint End)? newRange)
    {
        ScopedChanged?.Invoke(new SelectionChange(oldRange, newRange, null, null, false));
        Changed?.Invoke();
    }

    private Dictionary<SegmentKey, List<(int Start, int End, int Index)>> _highlights = [];
    private SegmentKey[] _highlightKeysByIndex = [];
    private int _currentHighlight = -1;

    public void SetHighlights(IReadOnlyList<(TextPoint Start, TextPoint End)> matches, int current)
    {
        var map = new Dictionary<SegmentKey, List<(int, int, int)>>();
        var keys = matches.Count > 0 ? new SegmentKey[matches.Count] : [];
        for (var i = 0; i < matches.Count; i++)
        {
            var (start, end) = matches[i];
            var key = new SegmentKey(start.Entry, start.BlockKey, start.Segment);
            keys[i] = key;
            if (!map.TryGetValue(key, out var list))
            {
                map[key] = list = [];
            }
            list.Add((start.Offset, end.Offset, i));
        }
        _highlights = map;
        _highlightKeysByIndex = keys;
        _currentHighlight = current;
        ScopedChanged?.Invoke(new SelectionChange(null, null, null, null, true));
        Changed?.Invoke();
    }

    public void SetCurrentHighlight(int current)
    {
        if (_currentHighlight == current) return;
        SegmentKey? oldKey = (uint)_currentHighlight < (uint)_highlightKeysByIndex.Length ? _highlightKeysByIndex[_currentHighlight] : null;
        SegmentKey? newKey = (uint)current < (uint)_highlightKeysByIndex.Length ? _highlightKeysByIndex[current] : null;
        _currentHighlight = current;
        ScopedChanged?.Invoke(new SelectionChange(null, null, oldKey, newKey, false));
        Changed?.Invoke();
    }

    public void ClearHighlights()
    {
        if (_highlights.Count == 0) return;
        _highlights = [];
        _highlightKeysByIndex = [];
        _currentHighlight = -1;
        ScopedChanged?.Invoke(new SelectionChange(null, null, null, null, true));
        Changed?.Invoke();
    }

    internal bool HasHighlights => _highlights.Count > 0;

    internal IReadOnlyList<(int Start, int End, int Index)>? GetRawHighlights(SegmentKey key, out int currentHighlight)
    {
        currentHighlight = _currentHighlight;
        return _highlights.TryGetValue(key, out var list) ? list : null;
    }

    public IEnumerable<(int Start, int End, bool Current)> GetHighlights(SegmentKey key, int length)
    {
        if (!_highlights.TryGetValue(key, out var list)) yield break;
        foreach (var (start, end, index) in list)
        {
            var s = Math.Clamp(start, 0, length);
            var e = Math.Clamp(end, 0, length);
            if (e > s) yield return (s, e, index == _currentHighlight);
        }
    }

    public (int Start, int End)? GetSegmentRange(SegmentKey key, int length)
    {
        if (key.Segment < 0 || Range is not { } range) return null;
        var segmentStart = key.At(0);
        var segmentEnd = key.At(int.MaxValue);
        if (range.End < segmentStart || range.Start > segmentEnd) return null;
        var start = range.Start <= segmentStart ? 0 : Math.Min(range.Start.Offset, length);
        var end = range.End >= key.At(length) ? length : Math.Min(range.End.Offset, length);
        return end > start ? (start, end) : null;
    }
}
