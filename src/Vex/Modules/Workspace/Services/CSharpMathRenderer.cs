using System;
using System.Threading;
using AwAUI;
using AwAUI.Graphics;
using CSharpMath.Atom;
using CSharpMath.Display;
using CSharpMath.Display.Displays;
using CSharpMath.Rendering.BackEnd;
using StreamMark.AwAUI.Extensions;

namespace Vex.Modules.Workspace.Services;

public sealed class CSharpMathRenderer : IMathRenderer
{
    public static CSharpMathRenderer Instance { get; } = new();

    internal const float LayoutPointSize = 100f;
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
                return new CSharpMathLayout(line);
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }
}

public sealed class CSharpMathLayout : MathLayout
{
    private readonly ListDisplay<Fonts, Glyph> _display;

    internal CSharpMathLayout(ListDisplay<Fonts, Glyph> display)
    {
        _display = display;
        _display.Position = new System.Drawing.PointF(0f, 0f);
    }

    public override double Width => _display.Width / CSharpMathRenderer.LayoutPointSize;
    public override double Ascent => _display.Ascent / CSharpMathRenderer.LayoutPointSize;
    public override double Descent => _display.Descent / CSharpMathRenderer.LayoutPointSize;

    public override void Draw(DrawingContext context, Point origin, double fontSize, Brush foreground)
    {
        var color = foreground is SolidColorBrush solid ? solid.Color : AwAUI.Color.Black;
        var scale = (float)(fontSize / CSharpMathRenderer.LayoutPointSize);
        context.Save();
        context.Translate(origin.X, origin.Y + (float)(Descent * fontSize));
        context.Transform(new System.Numerics.Matrix3x2(scale, 0f, 0f, -scale, 0f, 0f));
        _display.Draw(new GraphicsContext(new MathCanvas(context, color), null));
        context.Restore();
    }
}
