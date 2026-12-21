using System.Collections.Immutable;
using System.Globalization;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Diff;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>diff 的显示方式。</summary>
public enum DiffViewMode
{
    Markdown,
    Unified,
    Split,
}

/// <summary>
/// <c>```diff</c> / <c>```patch</c> 代码块：支持 Markdown / Unified / Split 三种模式，
/// 显示文件标题与增删统计、区段头、行号、增删底色、行内词级改动高亮，并可整块选择复制原始 diff。
/// </summary>
public sealed class DiffBlockView : BlockView
{
    internal const string ModeState = "diff.mode";
    private const double HeaderHeight = 34;

    private readonly DiffBodyView _body = new();
    private string _titleText = "diff";
    private bool _showStats;
    private string? _code;
    private DiffDocument _document = new([]);
    private bool _copied;
    private IDisposable? _copiedTimer;
    private DiffViewMode _titleMode;
    private string? _titleLanguage;

    public DiffViewMode Mode
    {
        get => _body.Mode;
        set
        {
            if (_body.Mode == value) return;
            _body.Mode = value;
            Context?.State.Set(TopKey, StateKey(ModeState, _body.Key.Segment), value);
            if (Context is not null && Block is not null)
            {
                var segment = _body.Key.Segment;
                Update(Context, Block, TopKey, ref segment);
            }
            InvalidateStructure();
        }
    }

    private DiffViewMode StackedMode =>
        Context?.Services.CodeBlocks.DiffMode is { } mode && mode != DiffViewMode.Split ? mode : DiffViewMode.Markdown;

    public DiffViewMode EffectiveMode => _body.EffectiveMode;
    public DiffDocument Document => _document;
    public string Code => _code ?? "";

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var code = (CodeBlock)block;
        var segmentKey = KeyFor(context, topKey, ref segment);
        var codeChanged = !ReferenceEquals(_code, code.Code) && _code != code.Code;
        if (codeChanged)
        {
            _code = code.Code;
            _document = UnifiedDiff.Parse(code.Code);
        }
        var targetMode = context.State.Get(topKey, StateKey(ModeState, segmentKey.Segment), context.Services.CodeBlocks.DiffMode);
        var modeChanged = _body.Mode != targetMode;
        _body.Mode = targetMode;

        var headerChanged = contextChanged || previous is null || codeChanged || modeChanged || _titleMode != targetMode || _titleLanguage != code.Language;
        if (headerChanged)
        {
            _titleMode = targetMode;
            _titleLanguage = code.Language;
            var files = _document.Files.Length;
            var plain = _body.Mode == DiffViewMode.Markdown;
            _titleText = plain ? code.Language ?? "diff" : files switch
            {
                0 => "diff",
                1 when _document.Files[0].DisplayPath is { } path => "diff · " + path,
                _ => $"diff · {files} files",
            };
            _showStats = !plain;
        }
        _body.Set(context, segmentKey, code.Code, _document);
        if (headerChanged) InvalidateStructure();
    }

    private async Task CopyAsync()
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

    protected override void OnDetachedFromTree()
    {
        base.OnDetachedFromTree();
        _copiedTimer?.Dispose();
        _copiedTimer = null;
    }

    public override void InvalidateVisual() => _body.InvalidateVisual();
    public override void InvalidateMeasure() => _body.InvalidateMeasure();

    public override Node BuildNode()
    {
        if (Context is null) return new Div();
        var style = Context.Style;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var target = _body.Mode == DiffViewMode.Split ? StackedMode : DiffViewMode.Split;

        var leftItems = new NodeList(3);
        leftItems.Add(new Text(_titleText)
        {
            Style = FormattableString.Invariant($"font-size:{style.CodeFontSize * 0.92:F1}px;color:{muted};font-family:monospace;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;"),
        });
        if (_showStats && (_document.Additions > 0 || _document.Deletions > 0))
        {
            var addColor = style.IsDark ? "#3fb950" : "#1a7f37";
            var delColor = style.IsDark ? "#f85149" : "#cf222e";
            if (_document.Additions > 0) leftItems.Add(new Text($"+{_document.Additions}") { Style = $"font-size:12px;font-weight:600;color:{addColor};font-family:monospace;" });
            if (_document.Deletions > 0) leftItems.Add(new Text($"-{_document.Deletions}") { Style = $"font-size:12px;font-weight:600;color:{delColor};font-family:monospace;" });
        }

        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;width:100%;background:{bg};border:1px solid {border};border-radius:{style.CornerRadius:F0}px;overflow:hidden;"),
            Children =
            [
                new Div
                {
                    Style = FormattableString.Invariant($"display:flex;align-items:center;justify-content:space-between;gap:8px;height:{HeaderHeight:F0}px;padding:0 8px 0 14px;border-bottom:1px solid {border};"),
                    Children =
                    [
                        new Div { Style = "display:flex;align-items:center;gap:8px;min-width:0;", Children = leftItems },
                        new Div
                        {
                            Style = "display:flex;align-items:center;gap:2px;flex-shrink:0;",
                            Children =
                            [
                                MarkdownActionButton.Build(
                                    target == DiffViewMode.Split ? MarkdownIcons.Split : MarkdownIcons.Unified,
                                    Context.Services.CodeBlocks.DiffModeText(target),
                                    style.SecondaryForegroundColor,
                                    style.HoverBackgroundColor,
                                    _body.Mode == DiffViewMode.Split,
                                    () => Mode = target),
                                MarkdownActionButton.Build(
                                    _copied ? MarkdownIcons.Check : MarkdownIcons.Copy,
                                    _copied ? "Copied" : "Copy",
                                    style.SecondaryForegroundColor,
                                    style.HoverBackgroundColor,
                                    false,
                                    () => _ = CopyAsync()),
                            ],
                        },
                    ],
                },
                new Div
                {
                    Style = "display:block;width:100%;overflow-x:auto;overflow-y:hidden;padding-bottom:6px;",
                    Children = [new DiffBodyViewHost { View = _body }],
                },
            ],
        };
    }

    public override IEnumerable<ISelectableSegment> Segments() => [_body];
}

/// <summary>diff 正文自绘视图：支持 Markdown / Unified / Split 模式、词级高亮与原始 diff 选区映射。</summary>
public sealed class DiffBodyView : ISelectableSegment
{
    private RenderContext? _context;
    private DrawingSurfaceElement? _surface;
    private string _code = "";
    private DiffDocument _document = new([]);
    private DiffViewMode _mode = DiffViewMode.Markdown;
    private DiffViewMode _effectiveMode = DiffViewMode.Markdown;
    private readonly List<DisplayRow> _rows = [];
    private float _rowHeight = 20f;
    private float _lastWidth = float.NaN;

    public SegmentKey Key { get; private set; }
    public string Text => _code;
    public Element? Element => _surface;
    public DiffViewMode Mode { get => _mode; set => _mode = value; }
    public DiffViewMode EffectiveMode => _effectiveMode;

    internal void Attach(DrawingSurfaceElement? surface)
    {
        _surface = surface;
        if (_context is not null)
        {
            _context.Selection.Changed -= OnSelectionChanged;
            if (surface is not null) _context.Selection.Changed += OnSelectionChanged;
        }
    }

    internal void Detach()
    {
        if (_context is not null) _context.Selection.Changed -= OnSelectionChanged;
        _surface = null;
    }

    public void Set(RenderContext context, SegmentKey key, string code, DiffDocument document)
    {
        if (_context is not null && !ReferenceEquals(_context.Selection, context.Selection))
        {
            _context.Selection.Changed -= OnSelectionChanged;
            if (_surface is not null) context.Selection.Changed += OnSelectionChanged;
        }
        else if (_context is null && _surface is not null)
        {
            context.Selection.Changed += OnSelectionChanged;
        }
        _context = context;
        Key = key;
        _code = code;
        _document = document;
        _lastWidth = float.NaN;
        InvalidateMeasure();
    }

    private void OnSelectionChanged() => InvalidateVisual();
    public void InvalidateVisual() => _surface?.InvalidatePaint();
    public void InvalidateMeasure() => _surface?.InvalidateLayout();

    private void BuildRows(float availableWidth)
    {
        var minSplit = (float)(_context?.Services.CodeBlocks.DiffSplitMinWidth ?? 600);
        var effective = _mode == DiffViewMode.Split && float.IsFinite(availableWidth) && availableWidth < minSplit
            ? DiffViewMode.Unified
            : _mode;
        if (_rows.Count > 0 && effective == _effectiveMode && MathF.Abs(_lastWidth - availableWidth) < 1f) return;

        _effectiveMode = effective;
        _lastWidth = availableWidth;
        _rows.Clear();
        _rowHeight = (float)(_context?.Style.CodeLineHeight ?? 20);

        if (effective == DiffViewMode.Markdown || _document.Files.Length == 0)
        {
            var pos = 0;
            while (pos <= _code.Length)
            {
                var nl = _code.IndexOf('\n', pos);
                var end = nl < 0 ? _code.Length : nl;
                var lineLen = end > pos && _code[end - 1] == '\r' ? end - pos - 1 : end - pos;
                var text = _code.Substring(pos, lineLen);
                var kind = text.StartsWith("@@", StringComparison.Ordinal) ? RowKind.Hunk
                    : text.StartsWith("+++", StringComparison.Ordinal) || text.StartsWith("---", StringComparison.Ordinal) || text.StartsWith("diff ", StringComparison.Ordinal) ? RowKind.Meta
                    : text.StartsWith('+') ? RowKind.Add
                    : text.StartsWith('-') ? RowKind.Delete
                    : RowKind.Context;
                _rows.Add(new DisplayRow(kind, text, null, null, null, pos, lineLen, default, null));
                if (nl < 0) break;
                pos = nl + 1;
            }
            return;
        }

        var rawLineStarts = ComputeLineStarts(_code);
        for (var fi = 0; fi < _document.Files.Length; fi++)
        {
            var file = _document.Files[fi];
            if (_document.Files.Length > 1 && file.DisplayPath is { } path)
            {
                _rows.Add(new DisplayRow(RowKind.File, path, null, null, null, 0, 0, null, null));
            }
            foreach (var hunk in file.Hunks)
            {
                _rows.Add(new DisplayRow(RowKind.Hunk, hunk.Header, null, null, null, 0, 0, null, null));
                var pairs = DiffLayout.Split(hunk);
                if (effective == DiffViewMode.Unified)
                {
                    // 为相邻配对行计算行内高亮区间
                    var inlineMap = new Dictionary<DiffLine, (int Start, int Length)>();
                    foreach (var pair in pairs)
                    {
                        if (pair.Left is { Kind: DiffLineKind.Deleted } l && pair.Right is { Kind: DiffLineKind.Added } r
                            && DiffLayout.ChangedRanges(l.Text, r.Text) is { } diff)
                        {
                            inlineMap[l] = diff.Old;
                            inlineMap[r] = diff.New;
                        }
                    }
                    foreach (var line in hunk.Lines)
                    {
                        var kind = line.Kind switch
                        {
                            DiffLineKind.Added => RowKind.Add,
                            DiffLineKind.Deleted => RowKind.Delete,
                            _ => RowKind.Context,
                        };
                        var prefix = line.Kind switch { DiffLineKind.Added => "+", DiffLineKind.Deleted => "-", _ => " " };
                        var srcStart = line.RawLine >= 0 && line.RawLine < rawLineStarts.Count ? rawLineStarts[line.RawLine] : 0;
                        var srcLen = line.Text.Length + 1;
                        (int Start, int Length)? ch = inlineMap.TryGetValue(line, out var c) ? c : null;
                        _rows.Add(new DisplayRow(kind, prefix + line.Text, null, line.OldNumber, line.NewNumber, srcStart, srcLen, ch, null));
                    }
                }
                else
                {
                    foreach (var pair in pairs)
                    {
                        var left = pair.Left;
                        var right = pair.Right;
                        var isContext = left is { Kind: DiffLineKind.Context } && ReferenceEquals(left, right);
                        var diff = !isContext && left is not null && right is not null ? DiffLayout.ChangedRanges(left.Text, right.Text) : null;
                        var refLine = left ?? right;
                        var srcStart = refLine is not null && refLine.RawLine >= 0 && refLine.RawLine < rawLineStarts.Count ? rawLineStarts[refLine.RawLine] : 0;
                        var srcLen = refLine is not null ? refLine.Text.Length + 1 : 0;
                        _rows.Add(new DisplayRow(
                            isContext ? RowKind.SplitContext : RowKind.SplitChange,
                            left?.Text,
                            right?.Text,
                            left?.OldNumber,
                            right?.NewNumber,
                            srcStart,
                            srcLen,
                            diff?.Old,
                            diff?.New));
                    }
                }
            }
        }
    }

    private static List<int> ComputeLineStarts(string code)
    {
        var list = new List<int> { 0 };
        for (var i = 0; i < code.Length; i++)
        {
            if (code[i] == '\n') list.Add(i + 1);
        }
        return list;
    }

    internal Size MeasureSurface(DrawingSurfaceMeasureContext ctx)
    {
        BuildRows(ctx.AvailableWidth);
        var w = float.IsFinite(ctx.AvailableWidth) ? ctx.AvailableWidth : 640f;
        return new Size(w, MathF.Max(_rowHeight, _rows.Count * _rowHeight));
    }

    internal void PaintSurface(DrawingSurfacePaintContext ctx)
    {
        if (_context is null) return;
        BuildRows(ctx.ContentBox.Width);
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        var style = _context.Style;
        var isDark = style.IsDark;

        var addBg = isDark ? Color.FromRgba(0x2E, 0xA0, 0x43, 0x2B) : Color.FromRgba(0x2D, 0xA4, 0x4E, 0x24);
        var addWordBg = isDark ? Color.FromRgba(0x2E, 0xA0, 0x43, 0x66) : Color.FromRgba(0x2D, 0xA4, 0x4E, 0x4D);
        var delBg = isDark ? Color.FromRgba(0xF8, 0x51, 0x49, 0x2B) : Color.FromRgba(0xCF, 0x22, 0x2E, 0x1F);
        var delWordBg = isDark ? Color.FromRgba(0xF8, 0x51, 0x49, 0x66) : Color.FromRgba(0xCF, 0x22, 0x2E, 0x45);
        var hunkBg = isDark ? Color.FromRgba(0x38, 0x8B, 0xFD, 0x22) : Color.FromRgba(0x09, 0x69, 0xDA, 0x14);
        var addFg = isDark ? Color.FromRgb(0x7E, 0xE7, 0x87) : Color.FromRgb(0x11, 0x63, 0x29);
        var delFg = isDark ? Color.FromRgb(0xFF, 0xA1, 0x98) : Color.FromRgb(0x82, 0x07, 0x1E);
        var hunkFg = isDark ? Color.FromRgb(0x79, 0xC0, 0xFF) : Color.FromRgb(0x09, 0x69, 0xDA);

        var fontSize = (float)style.CodeFontSize;
        var pNormal = MakeStyle(style, fontSize, _rowHeight, style.ForegroundColor);
        var pMuted = MakeStyle(style, fontSize, _rowHeight, style.SecondaryForegroundColor);
        var pHunk = MakeStyle(style, fontSize, _rowHeight, hunkFg);
        var pAdd = MakeStyle(style, fontSize, _rowHeight, addFg);
        var pDel = MakeStyle(style, fontSize, _rowHeight, delFg);
        var pNum = new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Right,
            TextStyle = new TextStyle
            {
                FontFamilies = style.MonospaceFontFamilies,
                FontSize = fontSize * 0.88f,
                Color = style.SecondaryForegroundColor.WithAlpha(0.75f),
                LineHeight = LineHeight.Pixels(_rowHeight),
            },
        };

        var selRange = _context.Selection.GetSegmentRange(Key, _code.Length);

        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var y = box.Y + i * _rowHeight;
            var rowRect = new Rect(box.X, y, box.Width, _rowHeight);

            if (row.Kind == RowKind.File)
            {
                dc.FillRect(rowRect, style.TableHeaderBackgroundColor);
                ctx.TextEngine.CreateLayout(row.LeftText ?? "", pMuted, box.Width - 28f).Paint(dc, new Point(box.X + 14f, y));
                continue;
            }
            if (row.Kind == RowKind.Hunk)
            {
                dc.FillRect(rowRect, hunkBg);
                ctx.TextEngine.CreateLayout(row.LeftText ?? "", pHunk, float.PositiveInfinity).Paint(dc, new Point(box.X + 14f, y));
                continue;
            }

            if (_effectiveMode == DiffViewMode.Split && row.Kind is RowKind.SplitContext or RowKind.SplitChange)
            {
                var half = box.Width * 0.5f;
                var numW = 38f;
                if (row.Kind == RowKind.SplitChange)
                {
                    if (row.LeftText is not null) dc.FillRect(new Rect(box.X, y, half, _rowHeight), delBg);
                    if (row.RightText is not null) dc.FillRect(new Rect(box.X + half, y, half, _rowHeight), addBg);
                }
                dc.FillRect(new Rect(box.X + half, y, 1f, _rowHeight), style.CodeBorderColor);
                if (row.OldLine is { } ol)
                {
                    ctx.TextEngine.CreateLayout(ol.ToString(CultureInfo.InvariantCulture), pNum, numW - 6f).Paint(dc, new Point(box.X, y));
                }
                if (row.LeftText is { } lt)
                {
                    var layout = ctx.TextEngine.CreateLayout(lt, pNormal, MathF.Max(20f, half - numW - 10f));
                    PaintInlineChange(dc, layout, new Point(box.X + numW + 4f, y), row.LeftChange, delWordBg);
                    layout.Paint(dc, new Point(box.X + numW + 4f, y));
                }
                if (row.NewLine is { } nl)
                {
                    ctx.TextEngine.CreateLayout(nl.ToString(CultureInfo.InvariantCulture), pNum, numW - 6f).Paint(dc, new Point(box.X + half + 1f, y));
                }
                if (row.RightText is { } rt)
                {
                    var layout = ctx.TextEngine.CreateLayout(rt, pNormal, MathF.Max(20f, half - numW - 10f));
                    PaintInlineChange(dc, layout, new Point(box.X + half + numW + 5f, y), row.RightChange, addWordBg);
                    layout.Paint(dc, new Point(box.X + half + numW + 5f, y));
                }
                continue;
            }

            if (row.Kind == RowKind.Add) dc.FillRect(rowRect, addBg);
            else if (row.Kind == RowKind.Delete) dc.FillRect(rowRect, delBg);

            if (selRange is { } sel && row.SourceLength > 0 && sel.End > row.SourceStart && sel.Start < row.SourceStart + row.SourceLength)
            {
                dc.FillRect(rowRect, style.SelectionBackgroundColor);
            }

            var textX = box.X + 14f;
            if (_effectiveMode == DiffViewMode.Unified)
            {
                if (row.OldLine is { } ol) ctx.TextEngine.CreateLayout(ol.ToString(CultureInfo.InvariantCulture), pNum, 32f).Paint(dc, new Point(box.X + 4f, y));
                if (row.NewLine is { } nl) ctx.TextEngine.CreateLayout(nl.ToString(CultureInfo.InvariantCulture), pNum, 32f).Paint(dc, new Point(box.X + 40f, y));
                textX = box.X + 82f;
            }

            var ps = row.Kind switch
            {
                RowKind.Add => _effectiveMode == DiffViewMode.Markdown ? pAdd : pNormal,
                RowKind.Delete => _effectiveMode == DiffViewMode.Markdown ? pDel : pNormal,
                RowKind.Meta => pMuted,
                _ => pNormal,
            };
            var textLayout = ctx.TextEngine.CreateLayout(row.LeftText ?? "", ps, float.PositiveInfinity);
            if (row.LeftChange is not null)
            {
                PaintInlineChange(dc, textLayout, new Point(textX, y), row.LeftChange, row.Kind == RowKind.Add ? addWordBg : delWordBg, offsetDelta: 1);
            }
            textLayout.Paint(dc, new Point(textX, y));
        }
    }

    private static void PaintInlineChange(DrawingContext dc, TextLayout layout, Point origin, (int Start, int Length)? change, Color bg, int offsetDelta = 0)
    {
        if (change is not { Length: > 0 } c) return;
        var rects = new List<Rect>();
        layout.GetSelectionRects(new TextRange(c.Start + offsetDelta, c.Start + c.Length + offsetDelta), rects);
        for (var r = 0; r < rects.Count; r++) dc.FillRoundRect(new RoundRect(rects[r].Offset(origin.X, origin.Y), 2f), bg);
    }

    private static ParagraphStyle MakeStyle(MarkdownStyle style, float fontSize, float lineHeight, Color color) => new()
    {
        LineHeight = LineHeight.Pixels(lineHeight),
        WhiteSpace = WhiteSpace.Pre,
        TabSize = 4,
        TextStyle = new TextStyle
        {
            FontFamilies = style.MonospaceFontFamilies,
            FontSize = fontSize,
            Color = color,
            LineHeight = LineHeight.Pixels(lineHeight),
        },
    };

    public int HitTest(Point point)
    {
        if (_rows.Count == 0 || _rowHeight <= 0) return 0;
        var idx = Math.Clamp((int)(point.Y / _rowHeight), 0, _rows.Count - 1);
        var row = _rows[idx];
        return Math.Clamp(row.SourceStart + (point.X > 120f ? row.SourceLength : 0), 0, _code.Length);
    }

    public Rect GetCharacterBounds(int offset)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.SourceLength > 0 && offset <= row.SourceStart + row.SourceLength)
            {
                return new Rect(14f, i * _rowHeight, 1f, _rowHeight);
            }
        }
        return new Rect(14f, 0, 1f, _rowHeight);
    }

    private enum RowKind : byte { File, Hunk, Meta, Context, Add, Delete, SplitContext, SplitChange }

    private readonly record struct DisplayRow(
        RowKind Kind,
        string? LeftText,
        string? RightText,
        int? OldLine,
        int? NewLine,
        int SourceStart,
        int SourceLength,
        (int Start, int Length)? LeftChange,
        (int Start, int Length)? RightChange);
}

internal sealed class DiffBodyViewHost : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private DiffBodyView? _attached;

    public required DiffBodyView View { get; set; }

    protected override bool PropsEqual(Component other) =>
        other is DiffBodyViewHost o && ReferenceEquals(View, o.View);

    protected override void AdoptProps(Component other)
    {
        var o = (DiffBodyViewHost)other;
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
