using System.Text;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using StreamMark.Core.Model;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Selection;

/// <summary>选区宿主：提供已实例化的文本片段、各文档的快照与源码。</summary>
public interface ISelectionHost
{
    Element? HostElement { get; }
    UIRoot? Root { get; }
    SelectionModel Selection { get; }
    IEnumerable<ISelectableSegment> RealizedSegments();
    IEnumerable<ISelectableSegment> RealizedSegmentsNearY(float clientY) => RealizedSegments();
    int EntryCount { get; }
    DocumentSnapshot? GetSnapshot(int entry);
    string GetSource(int entry, int start, int length);
    void OnSelectionDrag(Point clientPoint) { }
    Plugins.PluginRegistry? Plugins => null;
    void ScrollToPoint(TextPoint point) { }
    void OnContextMenuRequested(Point clientPoint) { }
    bool IsHostContent(Element? target) => false;
}

/// <summary>
/// 处理鼠标选择（单击定位、拖拽、双击选词、三击选段、Shift 扩展、键盘 Shift+方向键扩展）与复制。
/// 选区坐标与视图无关，复制时从块模型取文本，因此被虚拟化移出屏幕的块也能复制。
/// </summary>
public sealed class SelectionController
{
    private const float DragThreshold = 3f;
    private static readonly TimeSpan MultiClickInterval = TimeSpan.FromMilliseconds(450);

    private readonly ISelectionHost _host;
    private bool _dragging;
    private bool _pressPending;
    private Point _pressPoint;
    private long _pressPointerId = -1;
    private TimeSpan _lastClickTime;
    private Point _lastClickPoint;
    private int _clickCount;

    public SelectionController(ISelectionHost host) => _host = host;

    public SelectionModel Selection => _host.Selection;

    public void HandlePointerDown(PointerEvent e)
    {
        if (e.Button == PointerButtons.Right)
        {
            _host.OnContextMenuRequested(e.Position);
            e.PreventDefault();
            return;
        }
        if (e.Button != PointerButtons.Left) return;
        if (_host.IsHostContent(e.Target)) return;

        _host.HostElement?.Focus(new FocusOptions { PreventScroll = true });
        var now = StreamClock.Now;
        if (now - _lastClickTime <= MultiClickInterval
            && Math.Abs(e.Position.X - _lastClickPoint.X) <= 6
            && Math.Abs(e.Position.Y - _lastClickPoint.Y) <= 6)
        {
            _clickCount = Math.Min(_clickCount + 1, 3);
        }
        else
        {
            _clickCount = 1;
        }
        _lastClickTime = now;
        _lastClickPoint = e.Position;

        if (FindPoint(e.Position) is not { } hit)
        {
            Selection.Clear();
            return;
        }
        var (segment, position) = hit;
        switch (_clickCount)
        {
            case 2:
                var (start, end) = WordAt(segment.Text, position.Offset);
                Selection.Set(position with { Offset = start }, position with { Offset = end });
                break;
            case >= 3:
                Selection.Set(position with { Offset = 0 }, position with { Offset = segment.Text.Length });
                break;
            default:
                if (e.Modifiers.HasFlag(KeyModifiers.Shift) && Selection.Anchor is not null)
                {
                    Selection.Extend(position);
                }
                else
                {
                    Selection.Set(position, position);
                }
                break;
        }
        _dragging = false;
        _pressPending = _clickCount == 1;
        _pressPoint = e.Position;
        _pressPointerId = e.PointerId;
    }

    public void HandlePointerMove(PointerEvent e)
    {
        if (_pressPending && e.PointerId == _pressPointerId)
        {
            if (Math.Abs(e.Position.X - _pressPoint.X) + Math.Abs(e.Position.Y - _pressPoint.Y) < DragThreshold)
            {
                return;
            }
            _pressPending = false;
            _dragging = true;
            _host.HostElement?.SetPointerCapture(e.PointerId);
        }
        if (!_dragging || e.PointerId != _pressPointerId) return;
        _host.OnSelectionDrag(e.Position);
        if (FindPoint(e.Position) is { } hit)
        {
            Selection.Extend(hit.Point);
        }
    }

    public void HandlePointerUp(PointerEvent e)
    {
        if (e.PointerId != _pressPointerId) return;
        _pressPending = false;
        if (!_dragging) return;
        _dragging = false;
        _host.HostElement?.ReleasePointerCapture(e.PointerId);
    }

    public void HandleKeyDown(KeyEvent e)
    {
        if (e.HasPrimaryModifier && string.Equals(e.Key, "c", StringComparison.OrdinalIgnoreCase) && !Selection.IsEmpty)
        {
            e.PreventDefault();
            e.StopPropagation();
            _ = CopyAsync(asMarkdown: e.Modifiers.HasFlag(KeyModifiers.Shift));
        }
        else if (e.HasPrimaryModifier && string.Equals(e.Key, "a", StringComparison.OrdinalIgnoreCase))
        {
            e.PreventDefault();
            e.StopPropagation();
            SelectAll();
        }
        else if (e.Key == "Escape")
        {
            Selection.Clear();
        }
        else if (e.Modifiers.HasFlag(KeyModifiers.Shift) && ExtendByKey(e.Key, e.Modifiers))
        {
            e.PreventDefault();
            e.StopPropagation();
        }
    }

    public bool ExtendByKey(string key, KeyModifiers modifiers = KeyModifiers.Shift)
    {
        if (Selection.Active is not { } active) return false;
        var byWord = modifiers.HasFlag(KeyModifiers.Alt) || modifiers.HasFlag(KeyModifiers.Control);
        TextPoint? target = key switch
        {
            "ArrowLeft" => MoveHorizontal(active, -1, byWord),
            "ArrowRight" => MoveHorizontal(active, 1, byWord),
            "ArrowUp" => MoveVertical(active, -1),
            "ArrowDown" => MoveVertical(active, 1),
            "Home" => active with { Offset = 0 },
            "End" => SegmentLength(active) is { } length ? active with { Offset = length } : null,
            _ => null,
        };
        if (target is not { } point)
        {
            return key is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End";
        }
        Selection.Extend(point);
        return true;
    }

    private string? SegmentText(TextPoint point)
    {
        if (_host.GetSnapshot(point.Entry) is not { } snapshot) return null;
        foreach (var block in snapshot.Blocks)
        {
            if (block.Key == point.BlockKey)
            {
                var segments = BlockText.Segments(block, _host.Plugins);
                return point.Segment >= 0 && point.Segment < segments.Count ? segments[point.Segment].Content?.Text ?? segments[point.Segment].Raw ?? "" : null;
            }
        }
        return null;
    }

    private int? SegmentLength(TextPoint point) => SegmentText(point)?.Length;

    private TextPoint? MoveHorizontal(TextPoint point, int direction, bool byWord)
    {
        if (SegmentText(point) is not { } text) return null;
        if (direction < 0 ? point.Offset > 0 : point.Offset < text.Length)
        {
            var offset = point.Offset + direction;
            if (byWord)
            {
                offset = point.Offset;
                if (direction < 0)
                {
                    while (offset > 0 && char.IsWhiteSpace(text[offset - 1])) offset--;
                    while (offset > 0 && !char.IsWhiteSpace(text[offset - 1])) offset--;
                }
                else
                {
                    while (offset < text.Length && char.IsWhiteSpace(text[offset])) offset++;
                    while (offset < text.Length && !char.IsWhiteSpace(text[offset])) offset++;
                }
            }
            else if (direction < 0 && offset > 0 && char.IsLowSurrogate(text[offset]))
            {
                offset--;
            }
            else if (direction > 0 && offset < text.Length && char.IsLowSurrogate(text[offset]))
            {
                offset++;
            }
            return point with { Offset = offset };
        }
        return NeighbourSegment(point, direction) is { } neighbour
            ? direction < 0 ? neighbour with { Offset = SegmentLength(neighbour) ?? 0 } : neighbour with { Offset = 0 }
            : null;
    }

    private TextPoint? NeighbourSegment(TextPoint point, int direction)
    {
        TextPoint? previous = null;
        var found = false;
        for (var entry = 0; entry < _host.EntryCount; entry++)
        {
            if (_host.GetSnapshot(entry) is not { } snapshot) continue;
            foreach (var block in snapshot.Blocks)
            {
                var count = BlockText.Segments(block, _host.Plugins).Count;
                for (var s = 0; s < count; s++)
                {
                    var current = new TextPoint(entry, block.Key, s, 0);
                    if (found) return current;
                    if (entry == point.Entry && block.Key == point.BlockKey && s == point.Segment)
                    {
                        if (direction < 0) return previous;
                        found = true;
                    }
                    previous = current;
                }
            }
        }
        return null;
    }

    private TextPoint? MoveVertical(TextPoint point, int direction)
    {
        var key = new SegmentKey(point.Entry, point.BlockKey, point.Segment);
        var segment = _host.RealizedSegments().FirstOrDefault(s => s.Key == key);
        if (segment?.Element is not { } el) return null;
        var rect = segment.GetCharacterBounds(point.Offset);
        var origin = el.GetBoundingClientRect().TopLeft;
        foreach (var distance in new[] { 2f, rect.Height * 0.5f + 2f, rect.Height + 14f, rect.Height * 2f + 28f })
        {
            var probe = new Point(origin.X + rect.X + 1f, origin.Y + (direction < 0 ? rect.Top - distance : rect.Bottom + distance));
            if (FindPoint(probe) is not { } hit) continue;
            var sameLine = hit.Segment.Key == key && Math.Abs(hit.Segment.GetCharacterBounds(hit.Point.Offset).Top - rect.Top) < 1f;
            if (!sameLine) return hit.Point;
        }
        return null;
    }

    public void SelectAll()
    {
        for (var first = 0; first < _host.EntryCount; first++)
        {
            if (_host.GetSnapshot(first) is not { Count: > 0 } firstSnapshot) continue;
            for (var last = _host.EntryCount - 1; last >= first; last--)
            {
                if (_host.GetSnapshot(last) is not { Count: > 0 } lastSnapshot) continue;
                var lastBlock = lastSnapshot[lastSnapshot.Count - 1];
                var segments = BlockText.Segments(lastBlock, _host.Plugins);
                var end = segments.Count == 0
                    ? new TextPoint(last, lastBlock.Key, 0, 0)
                    : new TextPoint(last, lastBlock.Key, segments.Count - 1, segments[^1].Length);
                Selection.Set(new TextPoint(first, firstSnapshot[0].Key, 0, 0), end);
                return;
            }
        }
    }

    public async Task CopyAsync(bool asMarkdown = false)
    {
        var text = asMarkdown ? GetSelectedMarkdown() : GetSelectedText();
        if (!string.IsNullOrEmpty(text) && _host.Root?.Input.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public string GetSelectedText()
    {
        if (Selection.Range is not { } range) return "";
        var sb = new StringBuilder();
        var first = true;
        for (var entry = range.Start.Entry; entry <= range.End.Entry; entry++)
        {
            if (_host.GetSnapshot(entry) is not { } snapshot) continue;
            foreach (var block in snapshot.Blocks)
            {
                var blockStart = new TextPoint(entry, block.Key, 0, 0);
                var blockEnd = new TextPoint(entry, block.Key, int.MaxValue, int.MaxValue);
                if (blockEnd < range.Start || blockStart > range.End) continue;
                var segments = BlockText.Segments(block, _host.Plugins);
                for (var i = 0; i < segments.Count; i++)
                {
                    var key = new SegmentKey(entry, block.Key, i);
                    var segment = segments[i];
                    var s = range.Start <= key.At(0) ? 0 : range.Start > key.At(int.MaxValue) ? -1 : range.Start.Offset;
                    var e = range.End >= key.At(segment.Length) ? segment.Length : range.End < key.At(0) ? -1 : range.End.Offset;
                    if (s < 0 || e < 0 || e < s || (e == s && segment.Length > 0)) continue;
                    if (!first) sb.Append(i == 0 ? "\n\n" : segment.Separator);
                    if (s == 0) sb.Append(segment.Prefix);
                    sb.Append(segment.Slice(s, e, ComponentText));
                    first = false;
                }
            }
        }
        return sb.ToString();
    }

    private string? ComponentText(InlineObject obj) => _host.Plugins?.FindInlineComponent(obj.Value)?.ToPlainText(obj);

    public string GetSelectedMarkdown()
    {
        if (Selection.Range is not { } range) return "";
        var sb = new StringBuilder();
        for (var entry = range.Start.Entry; entry <= range.End.Entry; entry++)
        {
            if (_host.GetSnapshot(entry) is not { } snapshot) continue;
            int start = int.MaxValue, end = -1;
            foreach (var block in snapshot.Blocks)
            {
                var blockStart = new TextPoint(entry, block.Key, 0, 0);
                var blockEnd = new TextPoint(entry, block.Key, int.MaxValue, int.MaxValue);
                if (blockEnd < range.Start || blockStart > range.End) continue;
                start = Math.Min(start, block.Range.Start);
                end = Math.Max(end, block.Range.End);
            }
            if (end > start)
            {
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(_host.GetSource(entry, start, end - start).TrimEnd());
            }
        }
        return sb.ToString();
    }

    private (ISelectableSegment Segment, TextPoint Point)? FindPoint(Point clientPoint)
    {
        ISelectableSegment? best = null;
        var bestDistance = float.MaxValue;
        Rect bestRect = default;
        foreach (var segment in _host.RealizedSegmentsNearY(clientPoint.Y))
        {
            if (segment.Element is not { } el) continue;
            var rect = el.GetBoundingClientRect();
            if (rect.Width <= 0 && rect.Height <= 0) continue;
            if (clientPoint.X >= rect.Left && clientPoint.X <= rect.Right && clientPoint.Y >= rect.Top && clientPoint.Y <= rect.Bottom)
            {
                var local = new Point(clientPoint.X - rect.X, clientPoint.Y - rect.Y);
                return (segment, segment.Key.At(segment.HitTest(local)));
            }
            var distance = clientPoint.Y < rect.Top ? rect.Top - clientPoint.Y
                : clientPoint.Y > rect.Bottom ? clientPoint.Y - rect.Bottom : 0f;
            if (distance < bestDistance)
            {
                best = segment;
                bestDistance = distance;
                bestRect = rect;
            }
        }
        if (best is null) return null;
        int offset;
        if (clientPoint.Y < bestRect.Top) offset = 0;
        else if (clientPoint.Y > bestRect.Bottom) offset = best.Text.Length;
        else offset = best.HitTest(new Point(clientPoint.X - bestRect.X, clientPoint.Y - bestRect.Y));
        return (best, best.Key.At(offset));
    }

    internal static (int Start, int End) WordAt(string text, int offset)
    {
        if (text.Length == 0) return (0, 0);
        offset = Math.Clamp(offset, 0, text.Length - 1);
        static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';
        if (!IsWord(text[offset])) return (offset, offset + 1);
        var start = offset;
        while (start > 0 && IsWord(text[start - 1])) start--;
        var end = offset;
        while (end < text.Length && IsWord(text[end])) end++;
        return (start, end);
    }
}
