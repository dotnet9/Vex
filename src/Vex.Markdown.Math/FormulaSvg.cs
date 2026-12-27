using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using CSharpMath.Rendering.BackEnd;
using CSharpMath.Rendering.FrontEnd;
using CSharpMathColor = System.Drawing.Color;
using Path = CSharpMath.Rendering.FrontEnd.Path;

namespace Vex.FormulaMath;

public sealed record FormulaSvgGraphic(string Svg, double Width, double Height, double Descent);

public static class FormulaSvg
{
    public static FormulaSvgGraphic? TryRender(string latex, bool display, double fontSize, string foregroundHex)
    {
        if (string.IsNullOrWhiteSpace(latex) || !double.IsFinite(fontSize) || fontSize <= 0) return null;
        if (FormulaRenderer.Instance.Layout(latex, display, out _) is not FormulaLayout layout) return null;
        try
        {
            lock (FormulaRenderer.DrawGate)
            {
                var scale = (float)(fontSize / FormulaRenderer.LayoutPointSize);
                var width = layout.Width * fontSize;
                var height = (layout.Ascent + layout.Descent) * fontSize;
                var canvas = new SvgCanvas(
                    new Matrix3x2(scale, 0f, 0f, -scale, 0f, (float)(layout.Ascent * fontSize)),
                    ParseColor(foregroundHex));
                layout.Display.Draw(new GraphicsContext(canvas, null));
                return new FormulaSvgGraphic(canvas.ToSvg(width, height, latex, display), width, height, layout.Descent * fontSize);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[FormulaSvg] {error.Message}", error);
            return null;
        }
    }

    internal static CSharpMathColor ParseColor(string hex)
    {
        var value = hex.Trim().TrimStart('#');
        if (value.Length == 3)
        {
            value = string.Concat(value[0].ToString(), value[0].ToString(), value[1].ToString(), value[1].ToString(), value[2].ToString(), value[2].ToString());
        }
        if (value.Length >= 6
            && byte.TryParse(value[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red)
            && byte.TryParse(value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green)
            && byte.TryParse(value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
        {
            var alpha = value.Length >= 8
                && byte.TryParse(value.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : (byte)255;
            return CSharpMathColor.FromArgb(alpha, red, green, blue);
        }
        return CSharpMathColor.Black;
    }

    internal sealed class SvgCanvas : ICanvas
    {
        private readonly CSharpMathColor _defaultColor;
        private readonly Stack<Matrix3x2> _saved = new();
        private readonly StringBuilder _body = new();
        private Matrix3x2 _current;
        private CSharpMathColor? _currentColor;

        public SvgCanvas(Matrix3x2 initial, CSharpMathColor defaultColor)
        {
            _current = initial;
            _defaultColor = defaultColor;
        }

        public float Width => float.PositiveInfinity;
        public float Height => float.PositiveInfinity;

        public CSharpMathColor DefaultColor { get => _defaultColor; set { } }
        public CSharpMathColor? CurrentColor { get => _currentColor; set => _currentColor = value; }
        public PaintStyle CurrentStyle { get; set; } = PaintStyle.Fill;

        public Path StartNewPath() => new SvgPath(this, ResolveColor(), CurrentStyle);

        public void DrawLine(float x1, float y1, float x2, float y2, float lineThickness)
        {
            var from = Transform(x1, y1);
            var to = Transform(x2, y2);
            var thickness = CurrentStyle == PaintStyle.Fill ? lineThickness : 1f;
            _body.Append("<line x1=\"").Append(N(from.X)).Append("\" y1=\"").Append(N(from.Y))
                .Append("\" x2=\"").Append(N(to.X)).Append("\" y2=\"").Append(N(to.Y))
                .Append("\" stroke=\"").Append(Hex(ResolveColor()))
                .Append("\" stroke-width=\"").Append(N(thickness * EffectiveScale(_current)))
                .Append("\" stroke-linecap=\"round\"/>");
        }

        public void StrokeRect(float left, float top, float width, float height) =>
            AppendRect(left, top, width, height, ResolveColor(), PaintStyle.Stroke);

        public void FillRect(float left, float top, float width, float height) =>
            AppendRect(left, top, width, height, ResolveColor(), PaintStyle.Fill);

        public void Save() => _saved.Push(_current);
        public void Restore() { if (_saved.Count > 0) _current = _saved.Pop(); }
        public void Translate(float dx, float dy) => _current = Matrix3x2.CreateTranslation(dx, dy) * _current;
        public void Scale(float sx, float sy) => _current = Matrix3x2.CreateScale(sx, sy) * _current;

        public string ToSvg(double width, double height, string latex, bool block)
        {
            var builder = new StringBuilder();
            builder.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" overflow=\"visible\" width=\"")
                .Append(N((float)width)).Append("\" height=\"").Append(N((float)height))
                .Append("\" viewBox=\"0 0 ").Append(N((float)width)).Append(' ').Append(N((float)height)).Append('"');
            if (block)
            {
                builder.Append(" style=\"max-width:100%;height:auto\"");
            }
            builder.Append(" role=\"img\" aria-label=\"").Append(Escape(latex.Trim())).Append("\">");
            builder.Append(_body);
            builder.Append("</svg>");
            return builder.ToString();
        }

        internal void AppendPath(string data, CSharpMathColor color, PaintStyle style)
        {
            var attributes = new StringBuilder("d=\"").Append(data).Append('"');
            if (style == PaintStyle.Fill)
            {
                attributes.Append(" fill=\"").Append(Hex(color)).Append('"');
            }
            else
            {
                attributes.Append(" fill=\"none\" stroke=\"").Append(Hex(color))
                    .Append("\" stroke-width=\"").Append(N(EffectiveScale(_current)))
                    .Append("\" stroke-linecap=\"round\" stroke-linejoin=\"round\"");
            }
            if (color.A < 255)
            {
                attributes.Append(" fill-opacity=\"").Append(N(color.A / 255f)).Append('"');
            }
            _body.Append("<path ").Append(attributes).Append("/>");
        }

        private void AppendRect(float left, float top, float width, float height, CSharpMathColor color, PaintStyle style)
        {
            var a = Transform(left, top);
            var b = Transform(left + width, top);
            var c = Transform(left + width, top + height);
            var d = Transform(left, top + height);
            var data = string.Create(CultureInfo.InvariantCulture,
                $"M{N(a.X)} {N(a.Y)}L{N(b.X)} {N(b.Y)}L{N(c.X)} {N(c.Y)}L{N(d.X)} {N(d.Y)}Z");
            AppendPath(data, color, style);
        }

        private CSharpMathColor ResolveColor() => _currentColor ?? _defaultColor;

        internal PointF Transform(float x, float y)
        {
            var px = x * _current.M11 + y * _current.M21 + _current.M31;
            var py = x * _current.M12 + y * _current.M22 + _current.M32;
            return new PointF(px, py);
        }

        private static float EffectiveScale(Matrix3x2 m) => MathF.Sqrt(MathF.Abs(m.M11 * m.M22 - m.M12 * m.M21));

        internal static string Hex(CSharpMathColor color) =>
            FormattableString.Invariant($"#{color.R:X2}{color.G:X2}{color.B:X2}");

        internal static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Escape(string value) => value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }

    internal sealed class SvgPath : Path
    {
        private readonly SvgCanvas _canvas;
        private readonly CSharpMathColor _color;
        private readonly PaintStyle _style;
        private readonly StringBuilder _data = new();

        public SvgPath(SvgCanvas canvas, CSharpMathColor color, PaintStyle style)
        {
            _canvas = canvas;
            _color = color;
            _style = style;
        }

        public override CSharpMathColor? Foreground { get; set; }

        public override void MoveTo(float x0, float y0) => Command("M", _canvas.Transform(x0, y0));

        public override void LineTo(float x1, float y1) => Command("L", _canvas.Transform(x1, y1));

        public override void Curve3(float x1, float y1, float x2, float y2)
        {
            var control = _canvas.Transform(x1, y1);
            var end = _canvas.Transform(x2, y2);
            _data.Append('Q').Append(SvgCanvas.N(control.X)).Append(' ').Append(SvgCanvas.N(control.Y))
                .Append(' ').Append(SvgCanvas.N(end.X)).Append(' ').Append(SvgCanvas.N(end.Y));
        }

        public override void Curve4(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            var first = _canvas.Transform(x1, y1);
            var second = _canvas.Transform(x2, y2);
            var end = _canvas.Transform(x3, y3);
            _data.Append('C').Append(SvgCanvas.N(first.X)).Append(' ').Append(SvgCanvas.N(first.Y))
                .Append(' ').Append(SvgCanvas.N(second.X)).Append(' ').Append(SvgCanvas.N(second.Y))
                .Append(' ').Append(SvgCanvas.N(end.X)).Append(' ').Append(SvgCanvas.N(end.Y));
        }

        public override void CloseContour()
        {
            if (_data.Length > 0) _data.Append('Z');
        }

        public override void Dispose()
        {
            if (_data.Length == 0) return;
            _canvas.AppendPath(_data.ToString(), Foreground ?? _color, _style);
        }

        private void Command(string kind, PointF point) =>
            _data.Append(kind).Append(SvgCanvas.N(point.X)).Append(' ').Append(SvgCanvas.N(point.Y));
    }

    internal readonly record struct PointF(float X, float Y);
}
