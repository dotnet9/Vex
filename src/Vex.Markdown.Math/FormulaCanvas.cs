using System;
using System.Numerics;
using AwAUI;
using AwAUI.Graphics;
using CSharpMath.Rendering.FrontEnd;
using CSharpMathColor = System.Drawing.Color;
using Path = CSharpMath.Rendering.FrontEnd.Path;

namespace Vex.FormulaMath;

internal sealed class FormulaCanvas : ICanvas
{
    private readonly DrawingContext _context;
    private readonly CSharpMathColor _defaultColor;
    private CSharpMathColor? _currentColor;

    public FormulaCanvas(DrawingContext context, AwAUI.Color defaultColor)
    {
        _context = context;
        _defaultColor = ToCSharpMath(defaultColor);
    }

    public float Width => float.PositiveInfinity;
    public float Height => float.PositiveInfinity;

    public CSharpMathColor DefaultColor { get => _defaultColor; set { } }
    public CSharpMathColor? CurrentColor { get => _currentColor; set => _currentColor = value; }
    public PaintStyle CurrentStyle { get; set; } = PaintStyle.Fill;

    private AwAUI.Color EffectiveColor => _currentColor is { } c
        ? AwAUI.Color.FromRgba(c.R, c.G, c.B, c.A)
        : FromCSharpMath(_defaultColor);

    public Path StartNewPath() => new FormulaPath(_context, EffectiveColor, CurrentStyle);

    public void DrawLine(float x1, float y1, float x2, float y2, float lineThickness)
    {
        if (CurrentStyle == PaintStyle.Fill)
            _context.DrawLine(new Point(x1, y1), new Point(x2, y2), EffectiveColor, new Stroke(lineThickness));
        else
            this.StrokeLineOutline(x1, y1, x2, y2, lineThickness);
    }

    public void StrokeRect(float left, float top, float width, float height) =>
        _context.StrokeRect(new Rect(left, top, width, height), EffectiveColor, new Stroke(1f));

    public void FillRect(float left, float top, float width, float height) =>
        _context.FillRect(new Rect(left, top, width, height), EffectiveColor);

    public void Save() => _context.Save();
    public void Translate(float dx, float dy) => _context.Translate(dx, dy);
    public void Scale(float sx, float sy) => _context.Transform(new Matrix3x2(sx, 0f, 0f, sy, 0f, 0f));
    public void Restore() => _context.Restore();

    internal static CSharpMathColor ToCSharpMath(AwAUI.Color c) =>
        CSharpMathColor.FromArgb((int)MathF.Round(c.A * 255f), (int)MathF.Round(c.R * 255f),
            (int)MathF.Round(c.G * 255f), (int)MathF.Round(c.B * 255f));

    internal static AwAUI.Color FromCSharpMath(CSharpMathColor c) =>
        AwAUI.Color.FromRgba(c.R, c.G, c.B, c.A);
}

internal sealed class FormulaPath : Path
{
    private readonly DrawingContext _context;
    private readonly AwAUI.Color _color;
    private readonly PaintStyle _style;
    private readonly PathBuilder _builder = new();

    public FormulaPath(DrawingContext context, AwAUI.Color color, PaintStyle style)
    {
        _context = context;
        _color = color;
        _style = style;
    }

    public override CSharpMathColor? Foreground { get; set; }

    public override void MoveTo(float x0, float y0) => _builder.MoveTo(x0, y0);
    public override void LineTo(float x1, float y1) => _builder.LineTo(x1, y1);
    public override void Curve3(float x1, float y1, float x2, float y2) =>
        _builder.QuadTo(new Point(x1, y1), new Point(x2, y2));
    public override void Curve4(float x1, float y1, float x2, float y2, float x3, float y3) =>
        _builder.CubicTo(new Point(x1, y1), new Point(x2, y2), new Point(x3, y3));
    public override void CloseContour() => _builder.Close();

    public override void Dispose()
    {
        var path = _builder.ToPath();
        if (_style == PaintStyle.Fill) _context.FillPath(path, _color);
        else _context.StrokePath(path, _color, new Stroke(1f));
    }
}
