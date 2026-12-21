using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Platform;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Highlighting;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 代码块：头部（语言 / 路径、插件操作、下载、换行切换、复制）+ 行号 + 自绘语法高亮代码区 + 超长折叠栏。
/// 会话视图中的超长代码可拆成多段（<see cref="SetChunk"/>），共用同一个 <see cref="CodeBlockState"/> 与选区片段。
/// </summary>
public sealed class CodeBlockView : BlockView
{
    private const double HeaderHeight = 34;
    private const string WrapState = "code.wrap";
    internal const string ExpandedState = "code.expanded";

    private readonly CodeTextView _code = new();
    private string _titleText = "text";
    private int _parsedFirstLine = 1;
    private int _chunk;
    private int _chunkCount = 1;
    private int _linesPerChunk = int.MaxValue;
    private bool _collapsible;
    private bool _collapsed;
    private int _lineCount;
    private bool _lineNumbers;
    private bool _copied;
    private IDisposable? _copiedTimer;
    private SegmentKey _segmentKey;

    public string Code => _code.Text;
    public bool Wrap
    {
        get => _code.Wrap;
        set => _code.Wrap = value;
    }

    public (int Index, int Count) Chunk => (_chunk, _chunkCount);
    private bool IsFirstChunk => _chunk == 0;
    private bool IsLastChunk => _chunk == _chunkCount - 1;
    public bool IsCollapsed => _collapsed;

    public void SetChunk(int index, int count, int linesPerChunk)
    {
        _chunk = index;
        _chunkCount = Math.Max(1, count);
        _linesPerChunk = count <= 1 ? int.MaxValue : linesPerChunk;
        InvalidateStructure();
    }

    internal void SyncChunkMetadata(CodeBlock block, int count)
    {
        ReplaceBlockReference(block);
        _chunkCount = Math.Max(1, count);
        _code.SyncText(block.Code);
    }

    internal static bool ShouldCollapse(CodeBlock code, RenderContext context, int key, out int lines)
    {
        var existing = context.State.Get<CodeBlockState?>(key, CodeBlockState.StateName, null);
        lines = existing is not null && ReferenceEquals(existing.Code, code.Code) ? existing.LineCount : code.GetLineCount();
        var options = context.Services.CodeBlocks;
        return IsCollapsible(code, options, lines) && !context.State.Get(key, ExpandedState, false);
    }

    private static bool ShouldCollapse(CodeBlock code, RenderContext context, int key, int segment, int lines)
    {
        var options = context.Services.CodeBlocks;
        return IsCollapsible(code, options, lines) && !context.State.Get(key, StateKey(ExpandedState, segment), false);
    }

    private static bool IsCollapsible(CodeBlock code, CodeBlockOptions options, int lines) =>
        options.CollapseAfterLines > 0 && !code.IsOpen && lines > options.CollapseAfterLines && lines > options.CollapsedLines;

    public void ToggleExpanded()
    {
        if (Context is null || Block is not CodeBlock code || !_collapsible) return;
        Context.State.Set(TopKey, StateKey(ExpandedState, _segmentKey.Segment), _collapsed);
        var segment = _segmentKey.Segment;
        Update(Context, code, TopKey, ref segment);
        Context.OnCodeExpandedChanged?.Invoke(this);
    }

    public async Task CopyAsync()
    {
        if (Root?.Input.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(Code);
        _copied = true;
        InvalidateStructure();
        _copiedTimer?.Dispose();
        _copiedTimer = Root.Clock?.Schedule(TimeSpan.FromSeconds(1.5), () =>
        {
            _copied = false;
            _copiedTimer = null;
            InvalidateStructure();
        });
    }

    public async Task DownloadAsync()
    {
        if (Context is null || Block is not CodeBlock code) return;
        var fence = CodeFenceInfo.Parse(code.Info);
        var request = new CodeSaveRequest(CodeFileNames.Suggest(code.Language, fence.Path), code.Code, code.Language, fence.Path);
        if (Context.Services.CodeBlocks.Save is { } save)
        {
            await save(request);
            return;
        }
        if (Root?.StorageProvider is not { } storage) return;
        var file = await storage.SaveFileAsync(new FilePickerOptions { SuggestedFileName = request.SuggestedFileName });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        await writer.WriteAsync(request.Code);
    }

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var code = (CodeBlock)block;
        var headerChanged = false;
        if (contextChanged || previous is not CodeBlock old || old.Info != code.Info)
        {
            var fence = CodeFenceInfo.Parse(code.Info);
            _parsedFirstLine = fence.StartLine ?? 1;
            var title = string.IsNullOrEmpty(code.Language) ? "text" : code.Language;
            if (fence.Path is { } path)
            {
                title += " · " + path + (fence.StartLine is { } start ? $"#L{start}" + (fence.EndLine is { } end && end != start ? $"-{end}" : "") : "");
            }
            _titleText = title;
            headerChanged = true;
        }
        _segmentKey = KeyFor(context, topKey, ref segment);
        var seg = _segmentKey.Segment;
        var wrap = context.State.Get(topKey, StateKey(WrapState, seg), false);
        var shared = CodeBlockState.For(context, topKey, code.Language, seg, Root);
        shared.Update(code.Code, code.IsOpen);
        var options = context.Services.CodeBlocks;
        if (code.IsOpen)
        {
            context.State.Set(topKey, StateKey(ExpandedState, seg), true);
        }
        var oldCollapsed = _collapsed;
        var oldCollapsible = _collapsible;
        var oldLineNumbers = _lineNumbers;
        _lineCount = shared.LineCount;
        _collapsed = ShouldCollapse(code, context, topKey, seg, _lineCount) && _chunkCount == 1;
        _collapsible = (_chunkCount == 1 && IsCollapsible(code, options, _lineCount))
            || (_chunkCount > 1 && IsLastChunk && IsCollapsible(code, options, _lineCount));
        _lineNumbers = options.ShowLineNumbers;
        var lineStart = _linesPerChunk == int.MaxValue ? 0 : _chunk * _linesPerChunk;
        var maxLines = _collapsed ? options.CollapsedLines : _linesPerChunk;
        _code.Set(context, _segmentKey, shared, lineStart, maxLines, wrap, _lineNumbers, _parsedFirstLine);

        if (headerChanged || contextChanged || previous is null || oldCollapsed != _collapsed || oldCollapsible != _collapsible || oldLineNumbers != _lineNumbers)
        {
            InvalidateStructure();
        }
    }

    protected override void OnDetachedFromTree()
    {
        base.OnDetachedFromTree();
        _copiedTimer?.Dispose();
        _copiedTimer = null;
    }

    public override void InvalidateVisual() => _code.InvalidateVisual();
    public override void InvalidateMeasure() => _code.InvalidateMeasure();

    public override Node BuildNode()
    {
        if (Context is null || Block is not CodeBlock code) return new Div();
        var style = Context.Style;
        var options = Context.Services.CodeBlocks;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var topR = IsFirstChunk ? style.CornerRadius : 0f;
        var botR = IsLastChunk ? style.CornerRadius : 0f;
        var borderTop = IsFirstChunk ? $"1px solid {border}" : "none";
        var borderBottom = IsLastChunk ? $"1px solid {border}" : "none";

        var rows = new NodeList(3);
        if (IsFirstChunk)
        {
            var buttons = new NodeList(6);
            MarkdownActionButton.AddPluginActions(buttons, Context, BlockActionTargets.Code, code, this);
            if (options.ShowDownload)
            {
                buttons.Add(MarkdownActionButton.Build(MarkdownIcons.Download, "Download", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, () => _ = DownloadAsync()));
            }
            buttons.Add(MarkdownActionButton.Build(MarkdownIcons.Wrap, "Wrap lines", style.SecondaryForegroundColor, style.HoverBackgroundColor, Wrap, () =>
            {
                Wrap = !Wrap;
                Context.State.Set(TopKey, StateKey(WrapState, _segmentKey.Segment), Wrap);
                InvalidateStructure();
            }));
            buttons.Add(MarkdownActionButton.Build(_copied ? MarkdownIcons.Check : MarkdownIcons.Copy, _copied ? "Copied" : "Copy", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, () => _ = CopyAsync()));

            rows.Add(new Div
            {
                Style = FormattableString.Invariant($"display:flex;align-items:center;justify-content:space-between;gap:8px;height:{HeaderHeight:F0}px;padding:0 8px 0 14px;border-bottom:1px solid {border};"),
                Children =
                [
                    new Text(_titleText)
                    {
                        Style = FormattableString.Invariant($"font-size:{style.CodeFontSize * 0.92:F1}px;color:{muted};font-family:monospace;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;"),
                    },
                    new Div
                    {
                        Style = "display:flex;align-items:center;gap:2px;flex-shrink:0;",
                        Children = buttons,
                    },
                ],
            });
        }

        // 代码主体：未换行时支持横向滚动
        var bodyOverflow = Wrap ? "overflow:hidden;" : "overflow-x:auto;overflow-y:hidden;";
        var padTop = IsFirstChunk ? 10 : 0;
        var padBottom = IsLastChunk && !_collapsible ? 12 : 0;
        rows.Add(new Div
        {
            Style = FormattableString.Invariant($"display:block;width:100%;padding:{padTop}px 14px {padBottom}px 14px;{bodyOverflow}"),
            Children = [new CodeTextViewHost { View = _code }],
        });

        if (_collapsible)
        {
            var expandLabel = _collapsed ? options.ExpandText(_lineCount) : options.CollapseText();
            var expandBtn = MarkdownActionButton.Build(
                _collapsed ? MarkdownIcons.Chevron : MarkdownIcons.ChevronUp,
                expandLabel,
                style.SecondaryForegroundColor,
                style.HoverBackgroundColor,
                false,
                ToggleExpanded,
                expandLabel);
            rows.Add(new Div
            {
                Style = $"display:flex;align-items:center;justify-content:center;height:30px;border-top:1px solid {border};",
                Children = [expandBtn],
            });
        }

        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;width:100%;background:{bg};border-left:1px solid {border};border-right:1px solid {border};border-top:{borderTop};border-bottom:{borderBottom};border-radius:{topR:F0}px {topR:F0}px {botR:F0}px {botR:F0}px;overflow:hidden;"),
            Children = rows,
        };
    }

    public override IEnumerable<ISelectableSegment> Segments() => [_code];
}

/// <summary>自绘代码文本视图：按行增量缓存 <see cref="TextLayout"/>，支持语法高亮、行号、软换行与跨块选区/查找高亮。</summary>
internal sealed class CodeTextView : ISelectableSegment
{
    private RenderContext? _context;
    private CodeBlockState? _state;
    private DrawingSurfaceElement? _surface;
    private int _lineStart;
    private int _maxLines = int.MaxValue;
    private bool _wrap;
    private bool _showLineNumbers;
    private int _firstLineNumber = 1;
    private string _text = "";

    private readonly List<CachedLine> _lines = [];
    private readonly List<CachedLine> _prevLines = [];
    private readonly List<Rect> _rectScratch = [];
    private bool _linesDirty = true;
    private bool _forceRebuildAll = true;
    private float _gutterWidth;
    private float _cachedWrapWidth = float.NaN;
    private float _totalHeight;
    private float _totalWidth;

    public SegmentKey Key { get; private set; }
    public string Text => _state?.Code ?? _text;
    public Element? Element => _surface;

    public bool Wrap
    {
        get => _wrap;
        set
        {
            if (_wrap == value) return;
            _wrap = value;
            _cachedWrapWidth = float.NaN;
            InvalidateMeasure();
        }
    }

    internal void SyncText(string code) => _text = code;

    internal void Attach(DrawingSurfaceElement? surface)
    {
        _surface = surface;
        if (_context is not null)
        {
            _context.Selection.ScopedChanged -= OnSelectionChanged;
            if (surface is not null) _context.Selection.ScopedChanged += OnSelectionChanged;
        }
    }

    internal void Detach()
    {
        if (_context is not null) _context.Selection.ScopedChanged -= OnSelectionChanged;
        if (_state is not null) _state.HighlightUpdated -= OnHighlightUpdated;
        _surface = null;
    }

    public bool Set(RenderContext context, SegmentKey key, CodeBlockState state, int lineStart, int maxLines, bool wrap, bool showLineNumbers, int firstLineNumber)
    {
        var structureChanged = !ReferenceEquals(_context, context) || !ReferenceEquals(_state, state)
            || _lineStart != lineStart || _maxLines != maxLines || _wrap != wrap
            || _showLineNumbers != showLineNumbers || _firstLineNumber != firstLineNumber;
        var textChanged = !ReferenceEquals(_text, state.Code);
        var changed = structureChanged || textChanged || Key != key;

        if (_context is not null && !ReferenceEquals(_context.Selection, context.Selection))
        {
            _context.Selection.ScopedChanged -= OnSelectionChanged;
            if (_surface is not null) context.Selection.ScopedChanged += OnSelectionChanged;
        }
        else if (_context is null && _surface is not null)
        {
            context.Selection.ScopedChanged += OnSelectionChanged;
        }
        if (!ReferenceEquals(_state, state))
        {
            if (_state is not null) _state.HighlightUpdated -= OnHighlightUpdated;
            _state = state;
            state.HighlightUpdated += OnHighlightUpdated;
        }

        _context = context;
        Key = key;
        _lineStart = lineStart;
        _maxLines = maxLines;
        _wrap = wrap;
        _showLineNumbers = showLineNumbers;
        _firstLineNumber = firstLineNumber;
        _text = state.Code;

        if (structureChanged)
        {
            _forceRebuildAll = true;
            _linesDirty = true;
            InvalidateMeasure();
        }
        else if (textChanged)
        {
            _linesDirty = true;
            _surface?.InvalidateLayout();
        }
        return changed;
    }

    private void OnSelectionChanged(SelectionChange change)
    {
        if (change.Affects(Key)) InvalidateVisual();
    }

    private void OnHighlightUpdated()
    {
        _linesDirty = true;
        InvalidateVisual();
    }

    public void InvalidateVisual() => _surface?.InvalidatePaint();

    public void InvalidateMeasure()
    {
        _forceRebuildAll = true;
        _linesDirty = true;
        _surface?.InvalidateLayout();
    }

    private int VisibleLineCount => _state is null ? 0 : Math.Max(0, Math.Min(_state.LineCount - _lineStart, _maxLines));

    private static int ComputeTokenSignature(ImmutableArray<HighlightToken> tokens)
    {
        if (tokens.IsDefaultOrEmpty) return 0;
        var h = new HashCode();
        h.Add(tokens.Length);
        for (var i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            h.Add(t.Start);
            h.Add(t.Length);
            h.Add(t.Foreground);
            h.Add(t.Style);
        }
        return h.ToHashCode();
    }

    private void EnsureLines(TextEngine engine, float availableWidth)
    {
        if (_context is null || _state is null) return;
        var wrapW = _wrap && float.IsFinite(availableWidth) ? MathF.Max(80f, availableWidth) : float.PositiveInfinity;
        var widthSame = (float.IsPositiveInfinity(_cachedWrapWidth) && float.IsPositiveInfinity(wrapW))
            || MathF.Abs(_cachedWrapWidth - wrapW) < 0.5f;
        if (!_linesDirty && _lines.Count > 0 && widthSame)
        {
            return;
        }
        var widthChanged = !widthSame;
        _cachedWrapWidth = wrapW;

        var style = _context.Style;
        var fontSize = (float)style.CodeFontSize;
        var lineHeight = (float)style.CodeLineHeight;
        var count = VisibleLineCount;

        var newGutterW = 0f;
        if (_showLineNumbers && count > 0)
        {
            var lastNum = _firstLineNumber + _lineStart + count - 1;
            var digits = lastNum.ToString(CultureInfo.InvariantCulture).Length;
            newGutterW = MathF.Max(28f, digits * fontSize * 0.65f + 16f);
        }
        var gutterChanged = MathF.Abs(newGutterW - _gutterWidth) > 0.5f;
        _gutterWidth = newGutterW;

        var canReuse = !_forceRebuildAll && _lines.Count > 0;
        _prevLines.Clear();
        if (canReuse)
        {
            _prevLines.AddRange(_lines);
        }
        _lines.Clear();
        _forceRebuildAll = false;
        _linesDirty = false;

        var codeMaxW = float.IsFinite(wrapW) ? MathF.Max(40f, wrapW - _gutterWidth) : float.PositiveInfinity;
        var baseStyle = new TextStyle
        {
            FontFamilies = style.MonospaceFontFamilies,
            FontSize = fontSize,
            Color = style.ForegroundColor,
            LineHeight = LineHeight.Pixels(lineHeight),
        };
        var pStyle = new ParagraphStyle
        {
            TextStyle = baseStyle,
            LineHeight = LineHeight.Pixels(lineHeight),
            WhiteSpace = _wrap ? WhiteSpace.PreWrap : WhiteSpace.Pre,
            OverflowWrap = _wrap ? OverflowWrap.BreakWord : OverflowWrap.Normal,
            TabSize = 4,
        };
        ParagraphStyle? numStyle = _showLineNumbers
            ? new ParagraphStyle
            {
                TextAlign = global::AwAUI.Text.TextAlign.Right,
                TextStyle = new TextStyle
                {
                    FontFamilies = style.MonospaceFontFamilies,
                    FontSize = fontSize * 0.9f,
                    Color = style.SecondaryForegroundColor.WithAlpha(0.75f),
                    LineHeight = LineHeight.Pixels(lineHeight),
                },
            }
            : null;

        var y = 0f;
        var maxW = 0f;
        for (var i = 0; i < count; i++)
        {
            var lineIdx = _lineStart + i;
            var lineText = _state.LineText(lineIdx);
            var docOffset = _state.LineStarts[lineIdx];
            var tokens = _state.TokensFor(lineIdx, lineText);
            var tokSig = ComputeTokenSignature(tokens);

            // Incremental reuse: unchanged lines skip ParagraphBuilder & HarfBuzz shaping completely;
            // on wrap/gutter width change, only re-layout line breaking on the already-shaped TextLayout.
            if (canReuse && i < _prevLines.Count)
            {
                var prev = _prevLines[i];
                if (prev.LineIndex == lineIdx && prev.TokenSig == tokSig && string.Equals(prev.LineText, lineText, StringComparison.Ordinal))
                {
                    var reusedH = prev.Height;
                    if (widthChanged || gutterChanged)
                    {
                        prev.Layout.Layout(codeMaxW);
                        reusedH = MathF.Max(lineHeight, MathF.Ceiling(prev.Layout.Height));
                    }
                    var reusedNum = gutterChanged
                        ? (numStyle is not null
                            ? engine.CreateLayout((_firstLineNumber + lineIdx).ToString(CultureInfo.InvariantCulture), numStyle, MathF.Max(16f, _gutterWidth - 12f))
                            : null)
                        : prev.LineNumberLayout;
                    var reused = prev with { DocOffset = docOffset, Top = y, Height = reusedH, LineNumberLayout = reusedNum };
                    _lines.Add(reused);
                    maxW = MathF.Max(maxW, MathF.Ceiling(reused.Layout.Width));
                    y += reused.Height;
                    continue;
                }
            }

            TextLayout layout;
            if (tokens.IsDefaultOrEmpty || lineText.Length == 0)
            {
                layout = engine.CreateLayout(lineText.Length == 0 ? " " : lineText, pStyle, codeMaxW);
            }
            else
            {
                var pb = new ParagraphBuilder(pStyle, engine);
                var cursor = 0;
                for (var t = 0; t < tokens.Length; t++)
                {
                    var tok = tokens[t];
                    var s = Math.Clamp(tok.Start, cursor, lineText.Length);
                    var e = Math.Clamp(tok.Start + tok.Length, s, lineText.Length);
                    if (s > cursor) pb.AddText(lineText.AsSpan(cursor, s - cursor));
                    if (e > s)
                    {
                        var tokColor = tok.Foreground != 0
                            ? Color.FromRgba((byte)(tok.Foreground >> 16), (byte)(tok.Foreground >> 8), (byte)tok.Foreground, (byte)(tok.Foreground >> 24) is 0 ? (byte)255 : (byte)(tok.Foreground >> 24))
                            : style.ForegroundColor;
                        var ts = new TextStyle
                        {
                            FontFamilies = style.MonospaceFontFamilies,
                            FontSize = fontSize,
                            Color = tokColor,
                            FontWeight = (tok.Style & HighlightFontStyle.Bold) != 0 ? FontWeight.Bold : FontWeight.Normal,
                            FontStyle = (tok.Style & HighlightFontStyle.Italic) != 0 ? FontStyle.Italic : FontStyle.Normal,
                            Decoration = (tok.Style & HighlightFontStyle.Underline) != 0 ? TextDecorationLine.Underline : TextDecorationLine.None,
                            LineHeight = LineHeight.Pixels(lineHeight),
                        };
                        pb.PushStyle(ts);
                        pb.AddText(lineText.AsSpan(s, e - s));
                        pb.Pop();
                    }
                    cursor = e;
                }
                if (cursor < lineText.Length) pb.AddText(lineText.AsSpan(cursor));
                layout = pb.Build();
                layout.Layout(codeMaxW);
            }
            var numLayout = numStyle is not null
                ? engine.CreateLayout((_firstLineNumber + lineIdx).ToString(CultureInfo.InvariantCulture), numStyle, MathF.Max(16f, _gutterWidth - 12f))
                : null;
            var h = MathF.Max(lineHeight, MathF.Ceiling(layout.Height));
            maxW = MathF.Max(maxW, MathF.Ceiling(layout.Width));
            _lines.Add(new CachedLine(lineIdx, docOffset, lineText.Length, lineText, tokSig, y, h, layout, numLayout));
            y += h;
        }
        _prevLines.Clear();
        _totalHeight = MathF.Max(lineHeight, y);
        _totalWidth = _gutterWidth + maxW;
    }

    internal Size MeasureSurface(DrawingSurfaceMeasureContext ctx)
    {
        EnsureLines(ctx.TextEngine, ctx.AvailableWidth);
        var w = _wrap && float.IsFinite(ctx.AvailableWidth) ? ctx.AvailableWidth : MathF.Max(ctx.AvailableWidth is var av && float.IsFinite(av) ? av : 0f, _totalWidth);
        return new Size(w, _totalHeight);
    }

    internal void PaintSurface(DrawingSurfacePaintContext ctx)
    {
        if (_context is null || _state is null) return;
        EnsureLines(ctx.TextEngine, ctx.ContentBox.Width);
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        var style = _context.Style;
        var codeX = box.X + _gutterWidth;

        var selRange = _context.Selection.GetSegmentRange(Key, _state.Code.Length);
        var highlights = _context.Selection.GetRawHighlights(Key, out var currentHighlightIndex);
        var codeLen = _state.Code.Length;
        var hlStartIdx = 0;

        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i];
            var lineY = box.Y + line.Top;

            if (_showLineNumbers && line.LineNumberLayout is not null)
            {
                line.LineNumberLayout.Paint(dc, new Point(box.X, lineY));
            }

            if (highlights is not null && line.Length > 0)
            {
                var lineEnd = line.DocOffset + line.Length;
                while (hlStartIdx < highlights.Count && highlights[hlStartIdx].End <= line.DocOffset)
                {
                    hlStartIdx++;
                }
                for (var h = hlStartIdx; h < highlights.Count; h++)
                {
                    var (hs, he, hIdx) = highlights[h];
                    if (hs >= lineEnd) break;
                    var s = Math.Clamp(hs, 0, codeLen);
                    var e = Math.Clamp(he, 0, codeLen);
                    var ls = Math.Max(0, s - line.DocOffset);
                    var le = Math.Min(line.Length, e - line.DocOffset);
                    if (le <= ls) continue;
                    _rectScratch.Clear();
                    line.Layout.GetSelectionRects(new TextRange(ls, le), _rectScratch);
                    var bg = hIdx == currentHighlightIndex ? style.SearchCurrentBackgroundColor : style.SearchHighlightBackgroundColor;
                    for (var r = 0; r < _rectScratch.Count; r++) dc.FillRoundRect(new RoundRect(_rectScratch[r].Offset(codeX, lineY), 2f), bg);
                }
            }

            if (selRange is { } sel)
            {
                var ls = Math.Max(0, sel.Start - line.DocOffset);
                var le = Math.Min(line.Length, sel.End - line.DocOffset);
                if (le > ls)
                {
                    _rectScratch.Clear();
                    line.Layout.GetSelectionRects(new TextRange(ls, le), _rectScratch);
                    for (var r = 0; r < _rectScratch.Count; r++) dc.FillRect(_rectScratch[r].Offset(codeX, lineY), style.SelectionBackgroundColor);
                }
                else if (line.Length == 0 && sel.Start <= line.DocOffset && sel.End > line.DocOffset)
                {
                    dc.FillRect(new Rect(codeX, lineY, 6f, line.Height), style.SelectionBackgroundColor);
                }
            }

            if (line.Length > 0)
            {
                line.Layout.Paint(dc, new Point(codeX, lineY));
            }
        }
    }

    public int HitTest(Point point)
    {
        if (_lines.Count == 0) return 0;
        var lo = 0;
        var hi = _lines.Count - 1;
        while (lo < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            if (point.Y < _lines[mid].Top + _lines[mid].Height) hi = mid;
            else lo = mid + 1;
        }
        var line = _lines[lo];
        if (line.Length == 0) return line.DocOffset;
        var local = new Point(MathF.Max(0f, point.X - _gutterWidth), MathF.Max(0f, point.Y - line.Top));
        var rel = Math.Clamp(line.Layout.HitTest(local).Offset, 0, line.Length);
        return line.DocOffset + rel;
    }

    public Rect GetCharacterBounds(int offset)
    {
        if (_lines.Count == 0) return new Rect(_gutterWidth, 0, 1, (float)(_context?.Style.CodeLineHeight ?? 20));
        var lo = 0;
        var hi = _lines.Count - 1;
        while (lo < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            if (offset <= _lines[mid].DocOffset + _lines[mid].Length) hi = mid;
            else lo = mid + 1;
        }
        var target = _lines[lo];
        var rel = Math.Clamp(offset - target.DocOffset, 0, target.Length);
        var caret = target.Length == 0 ? new Rect(0, 0, 1, target.Height) : target.Layout.GetCaretRect(new TextPosition(rel));
        return new Rect(_gutterWidth + caret.X, target.Top + caret.Y, MathF.Max(1f, caret.Width), MathF.Max(target.Height, caret.Height));
    }

    private readonly record struct CachedLine(int LineIndex, int DocOffset, int Length, string LineText, int TokenSig, float Top, float Height, TextLayout Layout, TextLayout? LineNumberLayout);
}

internal sealed class CodeTextViewHost : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private CodeTextView? _attached;

    public required CodeTextView View { get; set; }

    protected override bool PropsEqual(Component other) =>
        other is CodeTextViewHost o && ReferenceEquals(View, o.View);

    protected override void AdoptProps(Component other)
    {
        var o = (CodeTextViewHost)other;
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
        View.Attach(_surfaceRef.Current as DrawingSurfaceElement);
    }

    protected override void OnUnmount()
    {
        _attached?.Detach();
        _attached = null;
    }

    protected override Node Build() => new DrawingSurface
    {
        Ref = _surfaceRef,
        Style = "display:block;width:100%;user-select:none;",
        ClipToBounds = false,
        Measure = View.MeasureSurface,
        Draw = View.PaintSurface,
    };
}
