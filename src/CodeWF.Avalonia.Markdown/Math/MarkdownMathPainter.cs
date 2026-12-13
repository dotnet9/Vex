using Avalonia.Media;

using CSharpMath.Rendering.FrontEnd;

namespace CodeWF.Avalonia.Markdown.MathRendering;

internal sealed class MarkdownMathPainter : MathPainter<AvaloniaMathCanvas, Color>
{
    public override ICanvas WrapCanvas(AvaloniaMathCanvas canvas) => canvas;

    public override System.Drawing.Color WrapColor(Color color) =>
        System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);

    public override Color UnwrapColor(System.Drawing.Color color) =>
        Color.FromArgb(color.A, color.R, color.G, color.B);
}
