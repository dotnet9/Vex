using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using StreamMark.AwAUI.Plugins;

namespace StreamMark.AwAUI.Rendering;

/// <summary>注音行内对象：正文上方绘制小号注音。</summary>
internal sealed class RubyInlineDrawable : InlineObjectDrawable
{
    private readonly TextLayout _ruby;
    private readonly TextLayout _body;
    private readonly Color _color;
    private readonly float _rubyHeight;

    public RubyInlineDrawable(TextEngine engine, string body, string ruby, float fontSize, Color color)
    {
        _color = color;
        _ruby = engine.CreateLayout(ruby, new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Center,
            TextStyle = new TextStyle { FontSize = fontSize * 0.55f, Color = color },
        }, float.PositiveInfinity);
        _body = engine.CreateLayout(body, new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Center,
            TextStyle = new TextStyle { FontSize = fontSize, Color = color },
        }, float.PositiveInfinity);
        _rubyHeight = _ruby.Height + 2f;
    }

    public override Size Size => new(MathF.Max(_body.Width, _ruby.Width) + 2f, _rubyHeight + _body.Height + 1f);

    public override float Baseline => _rubyHeight + (_body.Height * 0.8f);

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        _ruby.Paint(dc, new Point(origin.X + 1f, origin.Y));
        _body.Paint(dc, new Point(origin.X + 1f, origin.Y + _rubyHeight));
    }
}
