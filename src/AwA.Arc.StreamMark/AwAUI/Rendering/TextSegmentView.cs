using System.Collections.Immutable;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Platform;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 富文本片段视图（段落、标题、表格单元格、HTML 文本、折叠块标题等）：
/// 基于 AwAUI <see cref="DrawingSurface"/> + <see cref="ParagraphBuilder"/> / <see cref="TextLayout"/> 自绘：
/// 支持全部行内样式、内联代码/kbd 圆角底色（<see cref="InlineBoxEdges"/>）、公式/图片/复选框/引用标签占位（<see cref="PlaceholderStyle"/>）、
/// 跨块选区与查找高亮、流式逐批渐显（<see cref="TextLayout.Paint(DrawingContext, Point, int[], ReadOnlySpan{int}, int, Paint?)"/>）与末尾闪烁光标。
/// </summary>
public sealed class TextSegmentView : ISelectableSegment
{
    private InlineContent _content = InlineContent.Empty;
    private RenderContext? _context;
    private double _fontSize = 14;
    private FontWeight _fontWeight = FontWeight.Normal;
    private Color? _foreground;
    private global::AwAUI.Text.TextAlign _alignment = global::AwAUI.Text.TextAlign.Left;
    private bool _wrap = true;
    internal double TextIndent => _textIndent;

    private double _textIndent;

    private DrawingSurfaceElement? _surface;
    private UIRoot? _root;
    private TextLayout? _layout;
    private float _layoutWidth = float.NaN;
    private float _builtWidth = float.NaN;
    private bool _layoutDirty = true;
    private bool _hasWidthDependentPlaceholder;
    private bool _isDocumentTail;
    private int _hoverLink = -1;
    private int _hoverLinkStart;
    private int _hoverLinkEnd;
    private int _hoverCitation = -1;
    private bool[]? _linkAllowedCache;
    private InlineContent? _linkAllowedContent;

    private readonly List<InlineBoxRecord> _inlineBoxes = [];
    private readonly List<PlaceholderRecord> _placeholders = [];
    private readonly Dictionary<string, ImageSlot> _imageSlots = new(StringComparer.Ordinal);

    public bool HasFailedImageSlots
    {
        get
        {
            foreach (var slot in _imageSlots.Values)
            {
                if (slot.Status is ImageLoadStatus.Failed) return true;
            }
            return false;
        }
    }

    internal void RefreshRemoteImages()
    {
        foreach (var slot in _imageSlots.Values)
        {
            if (slot.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || slot.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                slot.ForceReload();
            }
        }
    }
    private readonly List<LineFragment> _fragScratch = [];
    private readonly List<Rect> _rectScratch = [];
    private readonly List<int> _boundaryScratch = [];
    private readonly List<LocalRevealBatch> _localBatches = [];
    private readonly StreamRevealPainter _revealPainter = new();
    private int _lastRecordedTextLen;
    private bool _initialRevealChecked;
    private StreamingState? _lastRecordedStreaming;
    private IDisposable? _fadeTimer;
    private StreamingState? _subscribedStreaming;

    public SegmentKey Key { get; private set; }
    public InlineContent Content => _content;
    public string Text => _content.Text;
    public Element? Element => _surface;
    public TextLayout? TextLayout => _layout;

    public bool IsDocumentTail
    {
        get => _isDocumentTail;
        set
        {
            if (_isDocumentTail == value) return;
            _isDocumentTail = value;
            if (value && !_initialRevealChecked && _context?.Streaming is { } streaming)
            {
                TryRecordInitialTailReveal(streaming);
            }
            SyncStreamingSubscription();
            InvalidateVisual();
            ScheduleFadeIfNeeded();
        }
    }

    internal void Attach(UIRoot? root, DrawingSurfaceElement? surface)
    {
        _root = root;
        _surface = surface;
        if (_context is not null)
        {
            _context.Selection.ScopedChanged -= OnSelectionChanged;
            if (surface is not null) _context.Selection.ScopedChanged += OnSelectionChanged;
        }
        SyncStreamingSubscription();
        if (surface is not null) ScheduleFadeIfNeeded();
    }

    internal void Detach()
    {
        if (_context is not null) _context.Selection.ScopedChanged -= OnSelectionChanged;
        if (_subscribedStreaming is not null)
        {
            _subscribedStreaming.CaretVisibilityChanged -= OnCaretVisibilityChanged;
            _subscribedStreaming.RevealOptionsChanged -= OnRevealOptionsChanged;
            _subscribedStreaming = null;
        }
        _fadeTimer?.Dispose();
        _fadeTimer = null;
        foreach (var slot in _imageSlots.Values) slot.Dispose();
        _imageSlots.Clear();
        _surface = null;
        _root = null;
    }

    public void Set(
        RenderContext context,
        SegmentKey key,
        InlineContent content,
        double fontSize,
        FontWeight weight = default,
        Color? foreground = null,
        global::AwAUI.Text.TextAlign alignment = global::AwAUI.Text.TextAlign.Left,
        bool wrap = true) =>
        SetTracked(context, key, content, fontSize, weight, foreground, alignment, wrap);

    internal bool SetTracked(
        RenderContext context,
        SegmentKey key,
        InlineContent content,
        double fontSize,
        FontWeight weight = default,
        Color? foreground = null,
        global::AwAUI.Text.TextAlign alignment = global::AwAUI.Text.TextAlign.Left,
        bool wrap = true,
        double textIndent = 0)
    {
        if (weight == default) weight = FontWeight.Normal;
        if (context.Inherited is { } inherited)
        {
            if (alignment == global::AwAUI.Text.TextAlign.Left && inherited.Align != Core.Model.TextAlign.Inherit)
            {
                alignment = inherited.Align switch
                {
                    Core.Model.TextAlign.Center => global::AwAUI.Text.TextAlign.Center,
                    Core.Model.TextAlign.Right => global::AwAUI.Text.TextAlign.Right,
                    Core.Model.TextAlign.Justify => global::AwAUI.Text.TextAlign.Justify,
                    _ => global::AwAUI.Text.TextAlign.Left,
                };
            }
            if (inherited.FontSize is { } px) fontSize *= px / context.Style.FontSize;
            else if (inherited.FontScale is { } scale) fontSize *= scale;
            if (inherited.Bold == true && weight.Value < FontWeight.Bold.Value) weight = FontWeight.Bold;
            foreground ??= HtmlPaint.Foreground(context, inherited.Foreground);
        }

        var keyChanged = Key != key;
        Key = key;
        var changed = !ReferenceEquals(_context, context)
            || (!ReferenceEquals(_content, content) && _content != content)
            || _fontSize != fontSize || _fontWeight != weight || _foreground != foreground
            || _alignment != alignment || _wrap != wrap
            || _textIndent != textIndent;
        if (!changed)
        {
            if (keyChanged) InvalidateVisual();
            return false;
        }
        if (_context is not null && !ReferenceEquals(_context.Selection, context.Selection))
        {
            _context.Selection.ScopedChanged -= OnSelectionChanged;
            if (_surface is not null) context.Selection.ScopedChanged += OnSelectionChanged;
        }
        else if (_context is null && _surface is not null)
        {
            context.Selection.ScopedChanged += OnSelectionChanged;
        }
        _context = context;
        _content = content;
        _fontSize = fontSize;
        _fontWeight = weight;
        _foreground = foreground;
        _alignment = alignment;
        _wrap = wrap;
        _textIndent = textIndent;
        _layoutDirty = true;
        RecordRevealDelta(context.Streaming, content.Text.Length);
        SyncStreamingSubscription();
        InvalidateMeasure();
        ScheduleFadeIfNeeded();
        return true;
    }

    private void RecordRevealDelta(StreamingState? streaming, int newLen)
    {
        if (!ReferenceEquals(streaming, _lastRecordedStreaming))
        {
            _localBatches.Clear();
            _lastRecordedTextLen = 0;
            _initialRevealChecked = false;
            _lastRecordedStreaming = streaming;
        }

        if (streaming is null || !streaming.FadeEnabled || streaming.RevealOptions.Kind == StreamRevealKind.None)
        {
            _localBatches.Clear();
            _lastRecordedTextLen = newLen;
            return;
        }

        var now = StreamClock.Now;
        if (_lastRecordedTextLen > 0 && newLen > _lastRecordedTextLen)
        {
            _localBatches.Add(new LocalRevealBatch(_lastRecordedTextLen, newLen, now));
            _initialRevealChecked = true;
        }
        else if (_lastRecordedTextLen == 0 && newLen > 0 && _isDocumentTail && !_initialRevealChecked)
        {
            TryRecordInitialTailReveal(streaming);
        }
        else if (newLen < _lastRecordedTextLen)
        {
            // 文档被重写/截断时裁剪过界的本地批次
            for (var i = _localBatches.Count - 1; i >= 0; i--)
            {
                var b = _localBatches[i];
                if (b.Start >= newLen) _localBatches.RemoveAt(i);
                else if (b.End > newLen) _localBatches[i] = b with { End = newLen };
            }
        }

        _lastRecordedTextLen = newLen;
        PruneExpiredBatches(streaming, now);
    }

    private void TryRecordInitialTailReveal(StreamingState streaming)
    {
        _initialRevealChecked = true;
        if (!streaming.FadeEnabled || streaming.RevealOptions.Kind == StreamRevealKind.None) return;
        var newLen = _content.Text.Length;
        if (newLen <= 0 || _localBatches.Count > 0) return;
        var snap = streaming.GetRevealSnapshot();
        var now = StreamClock.Now;
        if (snap.LatestCount > 0 && (now - snap.LatestTime) <= TimeSpan.FromMilliseconds(300))
        {
            var start = Math.Max(0, newLen - snap.LatestCount);
            _localBatches.Add(new LocalRevealBatch(start, newLen, snap.LatestTime));
        }
    }

    private void PruneExpiredBatches(StreamingState streaming, TimeSpan now)
    {
        if (_localBatches.Count == 0) return;
        var opts = streaming.RevealOptions;
        var cps = streaming.EffectiveCharsPerSecond;
        var removeCount = 0;
        while (removeCount < _localBatches.Count)
        {
            var b = _localBatches[removeCount];
            var keepSec = StreamRevealPainter.GetMaxKeepSeconds(opts, cps, b.End - b.Start);
            if (keepSec <= 0 || (now - b.Time).TotalSeconds >= keepSec)
            {
                removeCount++;
            }
            else
            {
                break;
            }
        }
        if (removeCount > 0)
        {
            _localBatches.RemoveRange(0, removeCount);
        }
    }

    public void InvalidateVisual() => _surface?.InvalidatePaint();

    public void InvalidateMeasure()
    {
        _layoutDirty = true;
        _surface?.InvalidateLayout();
    }

    private void OnSelectionChanged(SelectionChange change)
    {
        if (change.Affects(Key)) InvalidateVisual();
    }
    private void OnCaretVisibilityChanged() => InvalidateVisual();

    private void OnRevealOptionsChanged()
    {
        InvalidateVisual();
        ScheduleFadeIfNeeded();
    }

    private void SyncStreamingSubscription()
    {
        var target = _surface is not null && (_isDocumentTail || _localBatches.Count > 0) ? _context?.Streaming : null;
        if (ReferenceEquals(target, _subscribedStreaming)) return;
        if (_subscribedStreaming is not null)
        {
            _subscribedStreaming.CaretVisibilityChanged -= OnCaretVisibilityChanged;
            _subscribedStreaming.RevealOptionsChanged -= OnRevealOptionsChanged;
        }
        _subscribedStreaming = target;
        if (target is not null)
        {
            target.CaretVisibilityChanged += OnCaretVisibilityChanged;
            target.RevealOptionsChanged += OnRevealOptionsChanged;
        }
    }

    private void ScheduleFadeIfNeeded()
    {
        if (_context?.Streaming is not { } streaming)
        {
            _fadeTimer?.Dispose();
            _fadeTimer = null;
            return;
        }
        var now = StreamClock.Now;
        PruneExpiredBatches(streaming, now);
        var hasRevealAnim = streaming.FadeEnabled
            && streaming.RevealOptions.Kind != StreamRevealKind.None
            && _localBatches.Count > 0;
        var needsAnim = hasRevealAnim || (_isDocumentTail && streaming.IsActive && streaming.ShowCaret);
        if (!needsAnim)
        {
            _fadeTimer?.Dispose();
            _fadeTimer = null;
            return;
        }
        if (_fadeTimer is not null || _root?.Clock is not { } clock) return;
        var interval = hasRevealAnim ? TimeSpan.FromMilliseconds(16) : TimeSpan.FromMilliseconds(500);
        _fadeTimer = clock.Schedule(interval, OnAnimationTick);
    }

    private void OnAnimationTick()
    {
        _fadeTimer = null;
        InvalidateVisual();
        ScheduleFadeIfNeeded();
    }

    internal Size MeasureSurface(DrawingSurfaceMeasureContext ctx)
    {
        if (_context is null) return default;
        var maxW = _wrap ? ctx.AvailableWidth : float.PositiveInfinity;
        EnsureLayout(ctx.TextEngine, maxW);
        if (_layout is null) return new Size(0, (float)_context.Style.LineHeight);
        var w = float.IsFinite(ctx.AvailableWidth) && _alignment != global::AwAUI.Text.TextAlign.Left
            ? ctx.AvailableWidth
            : MathF.Min(ctx.AvailableWidth, MathF.Ceiling(_layout.Width));
        var h = MathF.Max((float)_context.Style.LineHeight, MathF.Ceiling(_layout.Height));
        return new Size(w, h);
    }

    internal void PaintSurface(DrawingSurfacePaintContext ctx)
    {
        if (_context is null) return;
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        var maxW = _wrap ? (box.Width > 0 ? box.Width : float.PositiveInfinity) : float.PositiveInfinity;
        EnsureLayout(ctx.TextEngine, maxW);
        if (_layout is null) return;

        var origin = new Point(box.X, box.Y);
        var style = _context.Style;

        // 1. 绘制内联盒背景（inline code、kbd、mark、HTML 背景）
        for (var i = 0; i < _inlineBoxes.Count; i++)
        {
            var rec = _inlineBoxes[i];
            _fragScratch.Clear();
            _layout.GetInlineBoxFragments(rec.BoxIndex, _fragScratch);
            for (var j = 0; j < _fragScratch.Count; j++)
            {
                var f = _fragScratch[j];
                var r = new Rect(origin.X + f.Left, origin.Y + f.ContentTop - 1f, MathF.Max(0, f.Width), MathF.Max(0, f.ContentBottom - f.ContentTop + 2f));
                if (rec.Background is { } bg)
                {
                    dc.FillRoundRect(new RoundRect(r, rec.Radius), bg);
                }
                if (rec.Border is { } border)
                {
                    dc.StrokeRoundRect(new RoundRect(r.Inflate(-0.5f), rec.Radius), border, new Stroke(1f));
                }
            }
        }

        // 2. 绘制查找结果高亮
        if (_context.Selection.HasHighlights)
        {
            foreach (var (s, e, current) in _context.Selection.GetHighlights(Key, _content.Text.Length))
            {
                _rectScratch.Clear();
                _layout.GetSelectionRects(new TextRange(s, e), _rectScratch);
                var bg = current ? style.SearchCurrentBackgroundColor : style.SearchHighlightBackgroundColor;
                for (var i = 0; i < _rectScratch.Count; i++)
                {
                    var r = _rectScratch[i].Offset(origin.X, origin.Y);
                    dc.FillRoundRect(new RoundRect(r, 2f), bg);
                }
            }
        }

        // 3. 绘制选区背景
        if (_context.Selection.GetSegmentRange(Key, _content.Text.Length) is { } sel)
        {
            _rectScratch.Clear();
            _layout.GetSelectionRects(new TextRange(sel.Start, sel.End), _rectScratch);
            for (var i = 0; i < _rectScratch.Count; i++)
            {
                dc.FillRect(_rectScratch[i].Offset(origin.X, origin.Y), style.SelectionBackgroundColor);
            }
        }

        // 4. 绘制文字（若处于流式入场动效期，委托 StreamRevealPainter 绘制对应效果）
        PaintTextWithTailFade(dc, ctx.TextEngine, origin);

        // 4b. 绘制悬停链接下划线（零重排、零重新整形）
        if (_hoverLink >= 0 && _hoverLinkEnd > _hoverLinkStart)
        {
            _rectScratch.Clear();
            _layout.GetSelectionRects(new TextRange(_hoverLinkStart, _hoverLinkEnd), _rectScratch);
            var underlineColor = style.LinkForegroundColor;
            for (var i = 0; i < _rectScratch.Count; i++)
            {
                var r = _rectScratch[i];
                var y = origin.Y + r.Bottom - 1.5f;
                dc.FillRect(new Rect(origin.X + r.X, y, r.Width, 1f), underlineColor);
            }
        }

        // 5. 绘制内嵌占位对象（行内公式、图片、复选框、Citation 标签等）
        for (var i = 0; i < _placeholders.Count; i++)
        {
            var pr = _placeholders[i];
            var rect = _layout.GetPlaceholderRect(pr.PlaceholderIndex).Offset(origin.X, origin.Y);
            pr.Drawable.Draw(dc, rect.TopLeft, ctx.TextEngine);
        }

        // 6. 绘制流式末尾块状光标
        if (_isDocumentTail && _context.Streaming is { IsActive: true, ShowCaret: true })
        {
            var caret = _layout.GetCaretRect(new TextPosition(_content.Text.Length)).Offset(origin.X, origin.Y);
            var h = caret.Height > 0 ? caret.Height : (float)_fontSize * 1.2f;
            var caretRect = new Rect(caret.X + 2f, caret.Y + h * 0.14f, MathF.Max(2f, (float)_fontSize * 0.16f), h * 0.72f);
            // 轻微呼吸透明度
            var phase = (Math.Sin(StreamClock.Now.TotalSeconds * 5.0) + 1.0) * 0.5;
            var alpha = (float)(0.35 + 0.65 * phase);
            dc.FillRoundRect(new RoundRect(caretRect, 1.5f), style.LinkForegroundColor.WithAlpha(alpha));
        }
    }

    private void PaintTextWithTailFade(DrawingContext dc, TextEngine textEngine, Point origin)
    {
        if (_layout is null) return;
        if (_context?.Streaming is not { FadeEnabled: true } streaming || _content.Text.Length == 0)
        {
            _layout.Paint(dc, origin);
            return;
        }
        var options = streaming.RevealOptions;
        if (options.Kind == StreamRevealKind.None || _localBatches.Count == 0)
        {
            _layout.Paint(dc, origin);
            return;
        }

        var now = StreamClock.Now;
        PruneExpiredBatches(streaming, now);
        if (_localBatches.Count == 0)
        {
            _layout.Paint(dc, origin);
            return;
        }

        var baseFg = _foreground ?? _context.Style.ForegroundColor;
        _revealPainter.Paint(
            dc,
            textEngine,
            _layout,
            origin,
            _content.Text,
            (float)_fontSize,
            baseFg,
            _context.Style.FontFamilies,
            options,
            streaming.EffectiveCharsPerSecond,
            _localBatches,
            now);
    }

    private void EnsureLayout(TextEngine engine, float maxWidth)
    {
        var sameWidth = (float.IsPositiveInfinity(_layoutWidth) && float.IsPositiveInfinity(maxWidth))
            || MathF.Abs(_layoutWidth - maxWidth) < 0.5f;
        if (!_layoutDirty && _layout is not null && sameWidth)
        {
            return;
        }
        var widthDelta = (float.IsPositiveInfinity(_builtWidth) && float.IsPositiveInfinity(maxWidth))
            ? 0f
            : MathF.Abs(_builtWidth - maxWidth);
        var needRebuild = _layoutDirty || _layout is null || (_hasWidthDependentPlaceholder && float.IsFinite(maxWidth) && widthDelta > 2f);
        if (needRebuild)
        {
            BuildParagraph(engine, maxWidth);
            _builtWidth = maxWidth;
            _layoutDirty = false;
        }
        _layout!.Layout(maxWidth);
        _layoutWidth = maxWidth;
    }

    private void BuildParagraph(TextEngine engine, float maxWidth)
    {
        var ctx = _context!;
        var style = ctx.Style;
        var baseFg = _foreground ?? style.ForegroundColor;
        var baseLineHeight = _fontSize == style.FontSize
            ? LineHeight.Pixels((float)style.LineHeight)
            : LineHeight.Multiple((float)(style.LineHeight / Math.Max(1.0, style.FontSize)));
        var baseTextStyle = new TextStyle
        {
            FontFamilies = style.FontFamilies,
            FontSize = (float)_fontSize,
            FontWeight = _fontWeight,
            Color = baseFg,
            LineHeight = baseLineHeight,
        };
        var pStyle = new ParagraphStyle
        {
            TextStyle = baseTextStyle,
            TextAlign = _alignment,
            LineHeight = baseLineHeight,
            TextIndent = (float)TextIndent,
            WhiteSpace = _wrap ? WhiteSpace.PreWrap : WhiteSpace.Pre,
            OverflowWrap = _wrap ? OverflowWrap.BreakWord : OverflowWrap.Normal,
        };

        _inlineBoxes.Clear();
        _placeholders.Clear();
        _hasWidthDependentPlaceholder = false;

        var text = _content.Text;
        var len = text.Length;
        if (len == 0)
        {
            _layout = new ParagraphBuilder(pStyle, engine).Build();
            return;
        }

        // Fast path: plain text with no spans or inline objects skips boundary sorting & ParagraphBuilder
        if (_content.Spans.Length == 0 && _content.Objects.Length == 0)
        {
            _layout = engine.CreateLayout(text, pStyle, maxWidth);
            return;
        }

        var builder = new ParagraphBuilder(pStyle, engine);

        // 收集并排序去重所有边界点（复用 _boundaryScratch，零 SortedSet / ToArray 分配）
        var spans = _content.Spans;
        var objects = _content.Objects;
        var spansSorted = true;
        var objectsSorted = true;
        var points = _boundaryScratch;
        points.Clear();
        points.Add(0);
        points.Add(len);
        for (var i = 0; i < spans.Length; i++)
        {
            var s = spans[i];
            if (i > 0 && s.Start < spans[i - 1].Start) spansSorted = false;
            points.Add(Math.Clamp(s.Start, 0, len));
            points.Add(Math.Clamp(s.End, 0, len));
        }
        for (var i = 0; i < objects.Length; i++)
        {
            var o = objects[i];
            if (i > 0 && o.Offset < objects[i - 1].Offset) objectsSorted = false;
            if (o.Offset >= 0 && o.Offset < len)
            {
                points.Add(o.Offset);
                points.Add(o.Offset + 1);
            }
        }
        points.Sort();
        var uniqueCount = 0;
        for (var i = 0; i < points.Count; i++)
        {
            if (uniqueCount == 0 || points[i] != points[uniqueCount - 1])
            {
                points[uniqueCount++] = points[i];
            }
        }

        var isStandaloneImage = objects.Length == 1 && len == 1 && objects[0].Kind == InlineObjectKind.Image;
        var spanCursor = 0;
        var objCursor = 0;

        for (var p = 0; p < uniqueCount - 1; p++)
        {
            var start = points[p];
            var end = points[p + 1];
            if (end <= start) continue;

            if (end == start + 1 && text[start] == InlineObject.Placeholder)
            {
                InlineObject? obj = null;
                if (objectsSorted)
                {
                    while (objCursor < objects.Length && objects[objCursor].Offset < start) objCursor++;
                    if (objCursor < objects.Length && objects[objCursor].Offset == start) obj = objects[objCursor];
                }
                else
                {
                    obj = FindObject(start);
                }
                if (obj is not null)
                {
                    var drawable = CreateDrawable(obj, ctx, engine, maxWidth, isStandaloneImage);
                    if (drawable is not null)
                    {
                        if (obj.Kind is InlineObjectKind.Image or InlineObjectKind.Component)
                        {
                            _hasWidthDependentPlaceholder = true;
                        }
                        var phIndex = builder.PlaceholderCount;
                        builder.AddPlaceholder(new PlaceholderStyle(drawable.Size.Width, drawable.Size.Height, PlaceholderAlignment.Baseline, drawable.Baseline));
                        _placeholders.Add(new PlaceholderRecord(phIndex, start, obj, drawable));
                        continue;
                    }
                }
            }

            InlineStyle flags = InlineStyle.None;
            int linkIndex = -1;
            int linkStart = start, linkEnd = end;
            int compIndex = -1;
            int textStyleIndex = -1;
            if (spansSorted)
            {
                while (spanCursor < spans.Length && spans[spanCursor].End <= start) spanCursor++;
                for (var i = spanCursor; i < spans.Length; i++)
                {
                    var sp = spans[i];
                    if (sp.Start >= end) break;
                    if (sp.Start <= start && sp.End >= end)
                    {
                        flags |= sp.Style;
                        if (sp.LinkIndex >= 0) { linkIndex = sp.LinkIndex; linkStart = sp.Start; linkEnd = sp.End; }
                        if (sp.ComponentIndex >= 0) compIndex = sp.ComponentIndex;
                        if (sp.TextStyleIndex >= 0) textStyleIndex = sp.TextStyleIndex;
                    }
                }
            }
            else
            {
                for (var i = 0; i < spans.Length; i++)
                {
                    var sp = spans[i];
                    if (sp.Start <= start && sp.End >= end)
                    {
                        flags |= sp.Style;
                        if (sp.LinkIndex >= 0) { linkIndex = sp.LinkIndex; linkStart = sp.Start; linkEnd = sp.End; }
                        if (sp.ComponentIndex >= 0) compIndex = sp.ComponentIndex;
                        if (sp.TextStyleIndex >= 0) textStyleIndex = sp.TextStyleIndex;
                    }
                }
            }

            // Fast path: unstyled plain run uses baseTextStyle directly (zero TextStyle allocation)
            if (flags == InlineStyle.None && linkIndex < 0 && compIndex < 0 && textStyleIndex < 0)
            {
                builder.AddText(text.AsSpan(start, end - start));
                continue;
            }

            CssColor? htmlFg = null, htmlBg = null;
            float? htmlFontSize = null;
            float? htmlFontScale = null;
            bool htmlBold = false;
            if (textStyleIndex >= 0 && textStyleIndex < _content.TextStyles.Length)
            {
                var ts = _content.TextStyles[textStyleIndex];
                htmlFg = ts.Foreground;
                htmlBg = ts.Background;
                if (ts.FontSize is { } fs) htmlFontSize = (float)fs;
                if (ts.FontScale is { } fsc) htmlFontScale = (float)fsc;
                htmlBold = ts.Bold == true;
            }

            var isAllowedLink = false;
            if (linkIndex >= 0 && linkIndex < _content.Links.Length && (flags & InlineStyle.IncompleteLink) == 0)
            {
                isAllowedLink = IsLinkAllowed(ctx, linkIndex, linkStart, linkEnd);
            }

            InlineComponentStyle? compStyle = null;
            if (compIndex >= 0 && compIndex < _content.Components.Length)
            {
                var comp = _content.Components[compIndex];
                if (ctx.Plugins.FindInlineComponent(comp.Name) is { } renderer)
                {
                    compStyle = renderer.GetStyle(comp, style);
                }
            }

            var isCode = (flags & InlineStyle.Code) != 0;
            var isKbd = (flags & InlineStyle.Keyboard) != 0;
            var isMark = (flags & InlineStyle.Mark) != 0;
            var isSub = (flags & InlineStyle.Subscript) != 0;
            var isSup = (flags & InlineStyle.Superscript) != 0;

            var runSize = (float)_fontSize;
            if (htmlFontSize is { } hpx) runSize = hpx;
            else if (htmlFontScale is { } hs) runSize *= hs;
            if (isCode || isKbd) runSize = MathF.Max(10f, runSize * 0.9f);
            if (isSub || isSup) runSize = MathF.Max(9f, runSize * 0.74f);

            var runWeight = ((flags & InlineStyle.Bold) != 0 || htmlBold) ? FontWeight.Bold : _fontWeight;
            if (compStyle?.Weight is { } cw) runWeight = cw;
            var runFontStyle = (flags & InlineStyle.Italic) != 0 ? FontStyle.Italic : FontStyle.Normal;
            var runFamilies = (isCode || isKbd) ? style.MonospaceFontFamilies : style.FontFamilies;

            var runFg = baseFg;
            if (isCode) runFg = style.InlineCodeForegroundColor;
            if (isAllowedLink) runFg = style.LinkForegroundColor;
            if (HtmlPaint.Foreground(ctx, htmlFg, htmlBg) is { } resolvedHtmlFg) runFg = resolvedHtmlFg;
            if (compStyle?.Foreground is { } compFg) runFg = compFg;

            var deco = TextDecorationLine.None;
            if ((flags & InlineStyle.Strikethrough) != 0) deco |= TextDecorationLine.LineThrough;
            if ((flags & InlineStyle.Underline) != 0 || (compStyle?.Underline == true))
            {
                deco |= TextDecorationLine.Underline;
            }

            float baselineShift = isSup ? runSize * 0.36f : isSub ? -runSize * 0.18f : 0f;

            var runStyle = new TextStyle
            {
                FontFamilies = runFamilies,
                FontSize = runSize,
                FontWeight = runWeight,
                FontStyle = runFontStyle,
                Color = runFg,
                Decoration = deco,
                BaselineShift = baselineShift,
                LineHeight = baseLineHeight,
            };

            Color? boxBg = null;
            Color? boxBorder = null;
            float boxRadius = 3f;
            float boxPad = 0f;
            if (isKbd)
            {
                boxBg = style.CodeBackgroundColor;
                boxBorder = style.CodeBorderColor;
                boxRadius = 4f;
                boxPad = 4f;
            }
            else if (isCode)
            {
                boxBg = style.InlineCodeBackgroundColor;
                boxRadius = 4f;
                boxPad = 3f;
            }
            else if (isMark)
            {
                boxBg = style.MarkBackgroundColor;
                boxRadius = 2f;
                boxPad = 1.5f;
            }
            else if (HtmlPaint.Background(ctx, htmlBg) is { } hbg)
            {
                boxBg = hbg;
                boxRadius = 2f;
                boxPad = 1.5f;
            }
            else if (compStyle?.Background is { } cbg)
            {
                boxBg = cbg;
                boxRadius = 3f;
                boxPad = 2f;
            }

            if (boxBg is not null || boxBorder is not null)
            {
                var boxIdx = builder.PushStyle(runStyle, new InlineBoxEdges(boxPad, boxPad));
                _inlineBoxes.Add(new InlineBoxRecord(boxIdx, boxBg, boxBorder, boxRadius));
                builder.AddText(text.AsSpan(start, end - start));
                builder.Pop();
            }
            else
            {
                builder.PushStyle(runStyle);
                builder.AddText(text.AsSpan(start, end - start));
                builder.Pop();
            }
        }

        _layout = builder.Build(_layout);
    }

    private InlineObject? FindObject(int offset)
    {
        for (var i = 0; i < _content.Objects.Length; i++)
        {
            if (_content.Objects[i].Offset == offset) return _content.Objects[i];
        }
        return null;
    }

    private (int LinkIndex, int Start, int End) FindLinkSpan(int offset)
    {
        for (var i = 0; i < _content.Spans.Length; i++)
        {
            var sp = _content.Spans[i];
            if (sp.LinkIndex >= 0 && sp.LinkIndex < _content.Links.Length && (sp.Style & InlineStyle.IncompleteLink) == 0 && offset >= sp.Start && offset < sp.End)
            {
                return (sp.LinkIndex, sp.Start, sp.End);
            }
        }
        return (-1, 0, 0);
    }

    private (int ComponentIndex, int Start, int End) FindComponentSpan(int offset)
    {
        for (var i = 0; i < _content.Spans.Length; i++)
        {
            var sp = _content.Spans[i];
            if (sp.ComponentIndex >= 0 && sp.ComponentIndex < _content.Components.Length && offset >= sp.Start && offset < sp.End)
            {
                return (sp.ComponentIndex, sp.Start, sp.End);
            }
        }
        return (-1, 0, 0);
    }

    private static float? ParseDimensionAttr(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var span = value.AsSpan().Trim();
        if (span.EndsWith("px", StringComparison.OrdinalIgnoreCase)) span = span[..^2].Trim();
        return float.TryParse(span, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;
    }

    private InlineObjectDrawable? CreateDrawable(InlineObject obj, RenderContext ctx, TextEngine engine, float maxWidth, bool isStandalone)
    {
        switch (obj.Kind)
        {
            case InlineObjectKind.Math:
                if (ctx.Plugins.Math is { } math && math.Layout(obj.Value, display: obj.Flag, out _) is { } mathLayout)
                {
                    return new MathInlineDrawable(mathLayout, (float)_fontSize, _foreground ?? ctx.Style.ForegroundColor);
                }
                return new ChipInlineDrawable(obj.Flag ? $"$${obj.Value}$$" : $"${obj.Value}$", (float)_fontSize * 0.9f, ctx.Style.SecondaryForegroundColor, ctx.Style.InlineCodeBackgroundColor, ctx.Style.MonospaceFontFamilies, engine);
            case InlineObjectKind.TaskCheckbox:
                return new CheckboxInlineDrawable(obj.Flag, (float)_fontSize, ctx.Style.SecondaryForegroundColor, ctx.Style.LinkForegroundColor);
            case InlineObjectKind.Image:
                var resolved = MarkdownServices.ResolveImageUrl(obj.Value, ctx.ImageBaseUri);
                if (!_imageSlots.TryGetValue(resolved, out var slot))
                {
                    slot = new ImageSlot(() => InvalidateMeasure(), () => _root);
                    _imageSlots[resolved] = slot;
                }
                var decodeW = float.IsFinite(maxWidth) && maxWidth > 0 ? (int)Math.Ceiling(maxWidth * (ctx.Services.Images.DecodeDensity ?? 2.0)) : 0;
                slot.Ensure(ctx.Services.Images, resolved, decodeW);
                return new ImageInlineDrawable(slot, obj.Alt ?? "", ctx.Style, maxWidth, ctx.ImageMaxSize, isStandalone,
                    ParseDimensionAttr(obj.Attributes["width"]), ParseDimensionAttr(obj.Attributes["height"]));
            case InlineObjectKind.Ruby:
                return new RubyInlineDrawable(engine, obj.Value, obj.Alt ?? "", (float)_fontSize, _foreground ?? ctx.Style.ForegroundColor);
            case InlineObjectKind.Component:
                if (ctx.Plugins.FindInlineComponent(obj.Value) is { } renderer)
                {
                    return renderer.CreateDrawable(obj, new InlineComponentContext(ctx.Style, (float)_fontSize, _foreground ?? ctx.Style.ForegroundColor, engine, maxWidth));
                }
                return null;
            default:
                return null;
        }
    }

    private bool IsLinkAllowed(RenderContext ctx, int linkIndex, int linkStart, int linkEnd)
    {
        if (!ReferenceEquals(_linkAllowedContent, _content) || _linkAllowedCache is null || _linkAllowedCache.Length != _content.Links.Length)
        {
            _linkAllowedContent = _content;
            _linkAllowedCache = new bool[_content.Links.Length];
            var text = _content.Text;
            var len = text.Length;
            for (var i = 0; i < _content.Links.Length; i++)
            {
                var l = _content.Links[i];
                var s0 = 0;
                var e0 = 0;
                for (var s = 0; s < _content.Spans.Length; s++)
                {
                    var sp = _content.Spans[s];
                    if (sp.LinkIndex == i)
                    {
                        s0 = Math.Clamp(sp.Start, 0, len);
                        e0 = Math.Clamp(sp.End, s0, len);
                        break;
                    }
                }
                _linkAllowedCache[i] = ctx.Services.Links.Evaluate(l.Url, text[s0..e0]) != LinkDecision.Block;
            }
        }
        return (uint)linkIndex < (uint)_linkAllowedCache.Length && _linkAllowedCache[linkIndex];
    }

    internal void HandlePointerMove(PointerEvent e)
    {
        if (_context is null || _layout is null || _surface is null) return;
        var local = ToLocal(e.Position);
        var pos = _layout.HitTest(local).Offset;

        var (linkIdx, linkStart, linkEnd) = FindLinkSpan(pos);
        if (linkIdx >= 0 && !IsLinkAllowed(_context, linkIdx, linkStart, linkEnd))
        {
            linkIdx = -1;
        }
        if (linkIdx != _hoverLink)
        {
            _hoverLink = linkIdx;
            _hoverLinkStart = linkIdx >= 0 ? Math.Clamp(linkStart, 0, _content.Text.Length) : 0;
            _hoverLinkEnd = linkIdx >= 0 ? Math.Clamp(linkEnd, _hoverLinkStart, _content.Text.Length) : 0;
            InvalidateVisual();
            if (linkIdx >= 0)
            {
                var l = _content.Links[linkIdx];
                var linkText = _content.Text[_hoverLinkStart.._hoverLinkEnd];
                _context.OnLinkHovered?.Invoke(new LinkHoveredEventArgs(l.Url, linkText));
            }
            else
            {
                _context.OnLinkHovered?.Invoke(new LinkHoveredEventArgs(null));
            }
        }

        // 检查 Citation 悬停卡片
        var hitCit = HitTestPlaceholderIndex(local);
        if (hitCit != _hoverCitation)
        {
            _hoverCitation = hitCit;
            if (hitCit >= 0 && _placeholders[hitCit].Object is { Kind: InlineObjectKind.Component, Value: "citation" } citObj
                && citObj.Attributes["id"] is { } id && _context.Services.Sources?.GetSource(id) is { } source)
            {
                var rect = _layout.GetPlaceholderRect(_placeholders[hitCit].PlaceholderIndex);
                var hostRect = _surface.GetBoundingClientRect();
                var anchorClient = new Rect(hostRect.X + rect.X, hostRect.Y + rect.Y, rect.Width, rect.Height);
                Action? open = source.Url is { Length: > 0 } u
                    ? () => _context.OnLinkClicked?.Invoke(new LinkClickedEventArgs(u, source.Title, _context.Services.Links.Evaluate(u, source.Title)))
                    : null;
                _context.SetOverlay?.Invoke(SourceCard.CreateOverlay(anchorClient, source, _context.Style, open, () => _context.SetOverlay?.Invoke(null)));
            }
        }
    }

    internal void HandlePointerLeave(PointerEvent e)
    {
        if (_hoverLink >= 0)
        {
            _hoverLink = -1;
            _hoverLinkStart = 0;
            _hoverLinkEnd = 0;
            InvalidateVisual();
            _context?.OnLinkHovered?.Invoke(new LinkHoveredEventArgs(null));
        }
        _hoverCitation = -1;
    }

    internal void HandlePointerUp(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left || _context is null || _layout is null || !_context.Selection.IsEmpty) return;
        var local = ToLocal(e.Position);

        // 1. 优先命中内嵌占位对象（图片、Citation 等）
        var phHit = HitTestPlaceholderIndex(local);
        if (phHit >= 0)
        {
            var pr = _placeholders[phHit];
            if (pr.Drawable is ImageInlineDrawable imgDraw)
            {
                if (imgDraw.Slot.Status == ImageLoadStatus.NeedsConsent)
                {
                    imgDraw.Slot.Approve();
                    e.StopPropagation();
                    return;
                }
                if (imgDraw.Slot.Status == ImageLoadStatus.Failed)
                {
                    imgDraw.Slot.Retry();
                    e.StopPropagation();
                    return;
                }
                if (imgDraw.Slot.Status == ImageLoadStatus.Loaded)
                {
                    var args = new ImageClickedEventArgs(imgDraw.Slot.Url, pr.Object.Alt);
                    _context.OnImageClicked?.Invoke(args);
                    if (!args.Handled && _context.Services.MediaZoom && imgDraw.Slot.Pipeline is { } pipeline)
                    {
                        var initial = imgDraw.Slot.AcquireLease();
                        _context.SetOverlay?.Invoke(new ImageViewer
                        {
                            Pipeline = pipeline,
                            Url = imgDraw.Slot.Url,
                            Alt = pr.Object.Alt,
                            InitialLease = initial,
                            Style = _context.Style,
                            OnClose = () => _context.SetOverlay?.Invoke(null),
                        });
                    }
                    e.StopPropagation();
                    return;
                }
            }
            else if (pr.Object.Kind == InlineObjectKind.Component)
            {
                var renderer = _context.Plugins.FindInlineComponent(pr.Object.Value);
                if (renderer?.IsClickable(pr.Object.Attributes) == true)
                {
                    var args = new ComponentClickedEventArgs(pr.Object.Value, pr.Object.Attributes);
                    _context.OnComponentClicked?.Invoke(args);
                    if (!args.Handled && pr.Object.Value == "citation" && pr.Object.Attributes["id"] is { } id
                        && _context.Services.Sources?.GetSource(id)?.Url is { Length: > 0 } url)
                    {
                        var decision = _context.Services.Links.Evaluate(url);
                        if (decision != LinkDecision.Block)
                        {
                            _context.OnLinkClicked?.Invoke(new LinkClickedEventArgs(url, null, decision));
                        }
                    }
                    e.StopPropagation();
                    return;
                }
            }
        }

        // 2. 命中链接
        var pos = _layout.HitTest(local).Offset;
        var (linkIdx, linkStart, linkEnd) = FindLinkSpan(pos);
        if (linkIdx >= 0)
        {
            var link = _content.Links[linkIdx];
            var linkText = _content.Text[Math.Clamp(linkStart, 0, _content.Text.Length)..Math.Clamp(linkEnd, 0, _content.Text.Length)];
            var decision = _context.Services.Links.Evaluate(link.Url, linkText);
            if (decision != LinkDecision.Block)
            {
                _context.OnLinkClicked?.Invoke(new LinkClickedEventArgs(link.Url, linkText, decision));
                e.StopPropagation();
                return;
            }
        }

        // 3. 命中成对行内组件
        var (compIdx, compStart, compEnd) = FindComponentSpan(pos);
        if (compIdx >= 0)
        {
            var comp = _content.Components[compIdx];
            var renderer = _context.Plugins.FindInlineComponent(comp.Name);
            if (renderer?.IsClickable(comp.Attributes) == true)
            {
                var compText = _content.Text[Math.Clamp(compStart, 0, _content.Text.Length)..Math.Clamp(compEnd, 0, _content.Text.Length)];
                var args = new ComponentClickedEventArgs(comp.Name, comp.Attributes, compText);
                _context.OnComponentClicked?.Invoke(args);
                if (!args.Handled && comp.Attributes["href"] is { Length: > 0 } href)
                {
                    var decision = _context.Services.Links.Evaluate(href, compText);
                    if (decision != LinkDecision.Block)
                    {
                        _context.OnLinkClicked?.Invoke(new LinkClickedEventArgs(href, compText, decision));
                    }
                }
                e.StopPropagation();
                return;
            }
        }
    }

    private int HitTestPlaceholderIndex(Point local)
    {
        if (_layout is null) return -1;
        for (var i = 0; i < _placeholders.Count; i++)
        {
            var rect = _layout.GetPlaceholderRect(_placeholders[i].PlaceholderIndex);
            if (local.X >= rect.Left && local.X <= rect.Right && local.Y >= rect.Top && local.Y <= rect.Bottom)
            {
                return i;
            }
        }
        return -1;
    }

    private Point ToLocal(Point clientPoint)
    {
        if (_surface is null) return clientPoint;
        var box = _surface.GetBoundingClientRect();
        return new Point(clientPoint.X - box.X, clientPoint.Y - box.Y);
    }

    public int HitTest(Point point)
    {
        if (_layout is null) return 0;
        return Math.Clamp(_layout.HitTest(point).Offset, 0, _content.Text.Length);
    }

    public Rect GetCharacterBounds(int offset)
    {
        if (_layout is null) return new Rect(0, 0, 1, (float)_fontSize * 1.4f);
        var caret = _layout.GetCaretRect(new TextPosition(Math.Clamp(offset, 0, _content.Text.Length)));
        return new Rect(caret.X, caret.Y, MathF.Max(1f, caret.Width), MathF.Max((float)_fontSize, caret.Height));
    }

    private readonly record struct InlineBoxRecord(int BoxIndex, Color? Background, Color? Border, float Radius);
    private readonly record struct PlaceholderRecord(int PlaceholderIndex, int TextOffset, InlineObject Object, InlineObjectDrawable Drawable);
}

/// <summary>托管单个 <see cref="TextSegmentView"/> 的轻量化 AwAUI 组件（零不必要重建）。</summary>
internal sealed class TextSegmentViewHost : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private TextSegmentView? _attached;

    public required TextSegmentView View { get; set; }

    protected override bool PropsEqual(Component other) =>
        other is TextSegmentViewHost o && ReferenceEquals(View, o.View);

    protected override void AdoptProps(Component other)
    {
        var o = (TextSegmentViewHost)other;
        if (!ReferenceEquals(View, o.View))
        {
            _attached?.Detach();
            _attached = null;
            View = o.View;
        }
    }

    protected override void OnMount()
    {
        _attached = View;
        View.Attach(Root, _surfaceRef.Current as DrawingSurfaceElement);
    }

    protected override void OnUnmount()
    {
        _attached?.Detach();
        _attached = null;
    }

    protected override Node Build()
    {
        return new DrawingSurface
        {
            Ref = _surfaceRef,
            Style = "display:block;width:100%;user-select:none;",
            ClipToBounds = false,
            Measure = View.MeasureSurface,
            Draw = View.PaintSurface,
            OnPointerMove = View.HandlePointerMove,
            OnPointerLeave = View.HandlePointerLeave,
            OnPointerUp = View.HandlePointerUp,
        };
    }
}
