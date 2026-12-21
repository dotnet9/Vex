using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;

namespace StreamMark.AwAUI.Rendering;

/// <summary>行内数学公式绘制对象。</summary>
internal sealed class MathInlineDrawable(MathLayout layout, float fontSize, Color foreground) : InlineObjectDrawable
{
    private readonly float _width = (float)(layout.Width * fontSize) + 2f;
    private readonly float _ascent = (float)(layout.Ascent * fontSize);
    private readonly float _descent = (float)(layout.Descent * fontSize);

    public override Size Size => new(_width, Math.Max(1f, _ascent + _descent));
    public override float Baseline => _ascent;

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        layout.Draw(dc, new Point(origin.X + 1f, origin.Y), fontSize, new SolidColorBrush(foreground));
    }
}

/// <summary>行内复选框绘制对象。</summary>
internal sealed class CheckboxInlineDrawable(bool isChecked, float fontSize, Color borderColor, Color accentColor) : InlineObjectDrawable
{
    private readonly float _box = MathF.Round(fontSize * 0.92f);

    public override Size Size => new(_box + 6f, _box + 2f);
    public override float Baseline => _box;

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        var rect = new Rect(origin.X, origin.Y + 1f, _box, _box);
        var r = MathF.Max(2.5f, _box * 0.22f);
        if (isChecked)
        {
            dc.FillRoundRect(new RoundRect(rect, r), accentColor);
            var pb = new PathBuilder();
            pb.MoveTo(rect.X + _box * 0.24f, rect.Y + _box * 0.52f);
            pb.LineTo(rect.X + _box * 0.44f, rect.Y + _box * 0.72f);
            pb.LineTo(rect.X + _box * 0.78f, rect.Y + _box * 0.30f);
            dc.StrokePath(pb.ToPath(), Color.White, new Stroke(MathF.Max(1.4f, _box * 0.13f), StrokeCap.Round, StrokeJoin.Round));
        }
        else
        {
            dc.StrokeRoundRect(new RoundRect(rect.Inflate(-0.6f), r), borderColor, new Stroke(1.2f));
        }
    }
}

/// <summary>圆角小标签（例如 &lt;Citation id="1" /&gt;）。</summary>
internal sealed class ChipInlineDrawable : InlineObjectDrawable
{
    private readonly TextLayout _layout;
    private readonly Color _background;

    public ChipInlineDrawable(string text, float fontSize, Color foreground, Color background, IReadOnlyList<string> fontFamilies, TextEngine engine)
    {
        _background = background;
        var style = new ParagraphStyle
        {
            TextStyle = new TextStyle
            {
                FontFamilies = fontFamilies,
                FontSize = fontSize,
                FontWeight = FontWeight.SemiBold,
                Color = foreground,
            },
        };
        _layout = engine.CreateLayout(text, style, float.PositiveInfinity);
    }

    public override Size Size => new(MathF.Ceiling(_layout.Width) + 10f, MathF.Ceiling(_layout.Height) + 2f);
    public override float Baseline => Size.Height * 0.8f;

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        var rect = new Rect(origin.X + 1f, origin.Y, Size.Width - 2f, Size.Height);
        dc.FillRoundRect(new RoundRect(rect, rect.Height * 0.5f), _background);
        _layout.Paint(dc, new Point(origin.X + 5f, origin.Y + 1f));
    }
}

/// <summary>行内 / 独立段图片绘制对象（支持加载中占位、需同意提示、失败重试、已加载矢量/位图绘制）。</summary>
internal sealed class ImageInlineDrawable : InlineObjectDrawable
{
    private readonly ImageSlot _slot;
    private readonly string _alt;
    private readonly MarkdownStyle _style;
    private readonly Size _size;

    public ImageInlineDrawable(ImageSlot slot, string alt, MarkdownStyle style, float maxWidth, Size? maxSize, bool isStandalone, float? explicitW, float? explicitH)
    {
        _slot = slot;
        _alt = alt;
        _style = style;
        _size = ComputeSize(slot, maxWidth, maxSize, isStandalone, explicitW, explicitH);
    }

    public ImageSlot Slot => _slot;
    public override Size Size => _size;
    public override float Baseline => _size.Height;

    private static Size ComputeSize(ImageSlot slot, float maxWidth, Size? maxSize, bool isStandalone, float? explicitW, float? explicitH)
    {
        var limitW = float.IsFinite(maxWidth) && maxWidth > 0 ? maxWidth : 640f;
        if (maxSize is { Width: > 0 } ms && float.IsFinite(ms.Width)) limitW = MathF.Min(limitW, ms.Width);
        var limitH = maxSize is { Height: > 0 } msh && float.IsFinite(msh.Height) ? msh.Height : (isStandalone ? 520f : 320f);

        float w, h;
        if (explicitW is > 0 && explicitH is > 0)
        {
            w = explicitW.Value;
            h = explicitH.Value;
        }
        else if (slot.PixelSize is { Width: > 0, Height: > 0 } ps)
        {
            w = ps.Width;
            h = ps.Height;
            if (explicitW is > 0) { h = h * (explicitW.Value / w); w = explicitW.Value; }
            else if (explicitH is > 0) { w = w * (explicitH.Value / h); h = explicitH.Value; }
        }
        else if (slot.Status is ImageLoadStatus.Failed or ImageLoadStatus.Blocked or ImageLoadStatus.NeedsConsent)
        {
            return new Size(MathF.Min(limitW, 260f), 44f);
        }
        else
        {
            w = explicitW is > 0 ? explicitW.Value : MathF.Min(limitW, isStandalone ? 320f : 120f);
            h = explicitH is > 0 ? explicitH.Value : (isStandalone ? 180f : 60f);
        }

        if (w > limitW)
        {
            var scale = limitW / w;
            w = limitW;
            h *= scale;
        }
        if (h > limitH)
        {
            var scale = limitH / h;
            h = limitH;
            w *= scale;
        }
        return new Size(MathF.Max(16f, MathF.Round(w)), MathF.Max(16f, MathF.Round(h)));
    }

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        var rect = new Rect(origin.X, origin.Y, _size.Width, _size.Height);
        var radius = _style.CornerRadius;
        if (_slot.Image is { } image)
        {
            dc.Save();
            dc.ClipRoundRect(new RoundRect(rect, radius));
            image.Draw(dc, rect);
            dc.Restore();
            return;
        }
        // 占位 / 状态框
        dc.FillRoundRect(new RoundRect(rect, radius), _style.CodeBackgroundColor);
        dc.StrokeRoundRect(new RoundRect(rect.Inflate(-0.5f), radius), _style.CodeBorderColor, new Stroke(1f));

        var message = _slot.Status switch
        {
            ImageLoadStatus.NeedsConsent => $"Load image from {_slot.Host} (click)",
            ImageLoadStatus.Failed => string.IsNullOrEmpty(_alt) ? "Image failed · Click to retry" : $"{_alt} (failed · click to retry)",
            ImageLoadStatus.Blocked => string.IsNullOrEmpty(_alt) ? "Image blocked" : $"{_alt} (blocked)",
            _ => string.IsNullOrEmpty(_alt) ? "Loading image…" : _alt,
        };
        var pStyle = new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Center,
            Ellipsis = "…",
            MaxLines = 2,
            TextStyle = new TextStyle
            {
                FontFamilies = _style.FontFamilies,
                FontSize = 12f,
                Color = _style.SecondaryForegroundColor,
            },
        };
        var layout = textEngine.CreateLayout(message, pStyle, MathF.Max(16f, _size.Width - 16f));
        layout.Paint(dc, new Point(rect.X + 8f, rect.Y + MathF.Max(4f, (_size.Height - layout.Height) * 0.5f)));
    }
}
