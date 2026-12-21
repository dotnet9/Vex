using System.Runtime.CompilerServices;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 块级公式视图：居中绘制，支持流式完整性守卫（<see cref="IsLikelyRenderable"/>）、50ms 后台防抖排版、
/// 保留上一帧成功结果、过宽等比缩小至 60%、源码回退与选区参与。
/// </summary>
public sealed class MathBlockView : BlockView, ISelectableSegment
{
    private MathLayout? _layout;
    private string _latex = "";
    private bool _wasOpen;
    private TextLayout? _source;
    private float _scale = 1f;
    private DrawingSurfaceElement? _surface;

    public SegmentKey Key { get; private set; }
    public string Text => _latex;
    public Element? Element => _surface;

    private float MathFontSize => (float)((Context?.Style.FontSize ?? 14) * 1.15);

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var math = (MathBlock)block;
        Key = KeyFor(context, topKey, ref segment);
        if (!contextChanged && math.Latex == _latex && math.IsOpen == _wasOpen) return;
        _latex = math.Latex;
        _wasOpen = math.IsOpen;
        var renderer = context.Services.Registry.Math;
        if (renderer is null)
        {
            CancelBackgroundWork();
            _layout = null;
            _source = null;
            InvalidateMeasure();
            return;
        }
        var trimmed = math.Latex.Trim();
        if (!math.IsOpen)
        {
            CancelBackgroundWork();
            _layout = renderer.Layout(trimmed, display: true, out _);
            _source = null;
            InvalidateMeasure();
            return;
        }
        if (!IsLikelyRenderable(trimmed.AsSpan()))
        {
            if (_layout is null) { _source = null; InvalidateMeasure(); }
            return;
        }
        var key = HashStreamingKey(trimmed, renderer);
        RunInBackground(
            key,
            async ct =>
            {
                await Task.Delay(50, ct).ConfigureAwait(false);
                var result = renderer.Layout(trimmed, display: true, out var error);
                return (result, error);
            },
            applied =>
            {
                if (applied.result is not null)
                {
                    _layout = applied.result;
                    _source = null;
                    InvalidateMeasure();
                }
                else if (_layout is null)
                {
                    _source = null;
                    InvalidateMeasure();
                }
            });
        if (_layout is null) { _source = null; InvalidateMeasure(); }
    }

    private static ulong HashStreamingKey(string trimmed, IMathRenderer renderer)
    {
        var hash = new HashCode();
        hash.Add(trimmed, StringComparer.Ordinal);
        hash.Add(RuntimeHelpers.GetHashCode(renderer));
        return (ulong)(uint)hash.ToHashCode() | ((ulong)(uint)trimmed.Length << 32);
    }

    internal static bool IsLikelyRenderable(ReadOnlySpan<char> latex)
    {
        if (latex.IsEmpty) return false;
        var braces = 0;
        var envs = 0;
        for (var i = 0; i < latex.Length; i++)
        {
            var ch = latex[i];
            if (ch == '\\')
            {
                if (i + 1 >= latex.Length) return false;
                var rest = latex[(i + 1)..];
                if (rest.StartsWith("begin{")) envs++;
                else if (rest.StartsWith("end{")) { if (--envs < 0) return false; }
                i++;
                continue;
            }
            if (ch == '{') braces++;
            else if (ch == '}' && --braces < 0) return false;
        }
        return braces == 0 && envs == 0;
    }

    public override void InvalidateVisual() => _surface?.InvalidatePaint();
    public override void InvalidateMeasure() => _surface?.InvalidateLayout();

    private Size MeasureSurface(DrawingSurfaceMeasureContext ctx)
    {
        if (_layout is { } layout)
        {
            var width = (float)(layout.Width * MathFontSize);
            _scale = float.IsFinite(ctx.AvailableWidth) && width > ctx.AvailableWidth && width > 0
                ? MathF.Max(0.6f, ctx.AvailableWidth / width)
                : 1f;
            var size = MathFontSize * _scale;
            var w = float.IsFinite(ctx.AvailableWidth) ? ctx.AvailableWidth : width;
            return new Size(w, (float)((layout.Ascent + layout.Descent) * size) + 8f);
        }
        if (Context is null) return default;
        var pStyle = new ParagraphStyle
        {
            WhiteSpace = WhiteSpace.PreWrap,
            OverflowWrap = OverflowWrap.BreakWord,
            TextStyle = new TextStyle
            {
                FontFamilies = Context.Style.MonospaceFontFamilies,
                FontSize = (float)Context.Style.CodeFontSize,
                Color = Context.Style.SecondaryForegroundColor,
            },
        };
        _source = ctx.TextEngine.CreateLayout(_latex, pStyle, ctx.AvailableWidth);
        return new Size(MathF.Min(ctx.AvailableWidth, MathF.Ceiling(_source.Width)), MathF.Max(20f, MathF.Ceiling(_source.Height)));
    }

    private void PaintSurface(DrawingSurfacePaintContext ctx)
    {
        if (Context is null) return;
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        var selected = Context.Selection.GetSegmentRange(Key, _latex.Length) is not null;
        if (_layout is { } layout)
        {
            var size = MathFontSize * _scale;
            var w = (float)(layout.Width * size);
            var h = (float)((layout.Ascent + layout.Descent) * size);
            var x = box.X + MathF.Max(0f, (box.Width - w) * 0.5f);
            var rect = new Rect(x, box.Y + 4f, w, h);
            if (selected) dc.FillRect(rect.Inflate(2f), Context.Style.SelectionBackgroundColor);
            layout.Draw(dc, rect.TopLeft, size, Context.Style.ForegroundBrush);
            return;
        }
        if (_source is not null)
        {
            if (selected) dc.FillRect(new Rect(box.X, box.Y, _source.Width, _source.Height), Context.Style.SelectionBackgroundColor);
            _source.Paint(dc, new Point(box.X, box.Y));
        }
    }

    public override Node BuildNode()
    {
        var surfaceRef = new Ref<Element>();
        return new DrawingSurface
        {
            Ref = surfaceRef,
            Style = "display:block;width:100%;user-select:none;",
            Measure = ctx =>
            {
                _surface = surfaceRef.Current as DrawingSurfaceElement ?? _surface;
                return MeasureSurface(ctx);
            },
            Draw = ctx =>
            {
                _surface = surfaceRef.Current as DrawingSurfaceElement ?? _surface;
                PaintSurface(ctx);
            },
        };
    }

    public int HitTest(Point point)
    {
        var w = _surface?.LastContentBox.Width ?? 200f;
        return point.X < w * 0.5f ? 0 : _latex.Length;
    }

    public Rect GetCharacterBounds(int offset)
    {
        var box = _surface?.LastContentBox ?? new Rect(0, 0, 100, 32);
        return new Rect(offset <= 0 ? 0 : box.Width, 0, 1f, MathF.Max(20f, box.Height));
    }
}
