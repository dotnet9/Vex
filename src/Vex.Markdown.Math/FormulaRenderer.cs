using System;
using System.Threading;
using AwAUI;
using AwAUI.Graphics;
using CSharpMath.Atom;
using CSharpMath.Display;
using CSharpMath.Display.Displays;
using CSharpMath.Rendering.BackEnd;
using StreamMark.AwAUI.Extensions;

namespace Vex.FormulaMath;

public sealed class FormulaRenderer : IMathRenderer
{
    public static FormulaRenderer Instance { get; } = new();

    internal const float LayoutPointSize = 100f;
    internal static readonly Lock DrawGate = new();
    private static readonly Fonts LayoutFonts = new([], LayoutPointSize);
    private static readonly Lock LayoutGate = new();

    public MathLayout? Layout(string latex, bool display, out string? error)
    {
        error = null;
        try
        {
            var parsed = LaTeXParser.MathListFromLaTeX(latex);
            parsed.Deconstruct(out var mathList, out var parseError);
            if (parseError is not null)
            {
                error = parseError;
                return null;
            }
            lock (LayoutGate)
            {
                var line = Typesetter.CreateLine(mathList, LayoutFonts, TypesettingContext.Instance,
                    display ? LineStyle.Display : LineStyle.Text);
                return new FormulaLayout(line);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[FormulaRenderer] {ex.Message}", ex);
            error = ex.Message;
            return null;
        }
    }
}

public sealed class FormulaLayout : MathLayout
{
    private readonly ListDisplay<Fonts, Glyph> _display;

    internal FormulaLayout(ListDisplay<Fonts, Glyph> display)
    {
        _display = display;
        _display.Position = new System.Drawing.PointF(0f, 0f);
    }

    internal ListDisplay<Fonts, Glyph> Display => _display;

    public override double Width => _display.Width / FormulaRenderer.LayoutPointSize;
    public override double Ascent => _display.Ascent / FormulaRenderer.LayoutPointSize;
    public override double Descent => _display.Descent / FormulaRenderer.LayoutPointSize;

    public override void Draw(DrawingContext context, Point origin, double fontSize, Brush foreground)
    {
        var color = foreground is SolidColorBrush solid ? solid.Color : AwAUI.Color.Black;
        var scale = (float)(fontSize / FormulaRenderer.LayoutPointSize);
        context.Save();
        context.Translate(origin.X, origin.Y + (float)(Ascent * fontSize));
        context.Transform(new System.Numerics.Matrix3x2(scale, 0f, 0f, -scale, 0f, 0f));
        _display.Draw(new GraphicsContext(new FormulaCanvas(context, color), null));
        context.Restore();
    }
}
