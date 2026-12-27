using AwAUI;
using AwAUI.Graphics;
using Vex.FormulaMath;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class FormulaMathTests
{
    [Fact]
    public void Layout_Fraction_ProducesPositiveEmMetrics()
    {
        var layout = FormulaRenderer.Instance.Layout(@"\frac{a}{b}+x^2", display: true, out var error);
        Assert.Null(error);
        Assert.NotNull(layout);
        Assert.True(layout!.Width > 0);
        Assert.True(layout.Ascent > 0);
        Assert.True(layout.Descent >= 0);
        Assert.True(double.IsFinite(layout.Width));
    }

    [Theory]
    [InlineData(@"\sqrt{x^2+y_1}")]
    [InlineData(@"\sum_{i=1}^{n} i")]
    [InlineData(@"\int_0^\infty e^{-x}\,dx")]
    [InlineData(@"\begin{pmatrix} a & b \\ c & d \end{pmatrix}")]
    [InlineData(@"\lim_{x \to 0} \frac{\sin x}{x} = 1")]
    public void Layout_CommonFormulas_Succeed(string latex)
    {
        var layout = FormulaRenderer.Instance.Layout(latex, display: true, out var error);
        Assert.Null(error);
        Assert.NotNull(layout);
    }

    [Fact]
    public void Layout_InvalidLatex_ReturnsNullWithError()
    {
        var layout = FormulaRenderer.Instance.Layout(@"\frac{a}{", display: true, out var error);
        Assert.Null(layout);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Layout_InlineAndDisplay_DifferInMetrics()
    {
        var inline = FormulaRenderer.Instance.Layout(@"\sum_{i=1}^n", display: false, out _);
        var displayMode = FormulaRenderer.Instance.Layout(@"\sum_{i=1}^n", display: true, out _);
        Assert.NotNull(inline);
        Assert.NotNull(displayMode);
        Assert.NotEqual(inline!.Ascent, displayMode!.Ascent);
    }

    [Fact]
    public void Draw_EmitsCommandsIntoContext()
    {
        var layout = FormulaRenderer.Instance.Layout("x+y", display: true, out var error);
        Assert.Null(error);
        Assert.NotNull(layout);
        using var context = new DrawingContext();
        layout!.Draw(context, new Point(0, 0), 17, new SolidColorBrush(AwAUI.Color.Black));
        Assert.True(context.CommandByteLength > 0);
    }

    [Fact]
    public void Layout_IsSizeIndependent_WhicheverFontSizeRequested()
    {
        var first = FormulaRenderer.Instance.Layout(@"\frac{1}{2}", display: true, out _);
        var second = FormulaRenderer.Instance.Layout(@"\frac{1}{2}", display: true, out _);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.Width, second!.Width, 4);
        Assert.Equal(first.Ascent, second.Ascent, 4);
    }

    [Fact]
    public void TryRenderSvg_ProducesSelfContainedSvg()
    {
        var graphic = FormulaSvg.TryRender(@"\sqrt{2}", display: true, 18, "#1f2328");
        Assert.NotNull(graphic);
        Assert.StartsWith("<svg", graphic!.Svg);
        Assert.Contains("<path", graphic.Svg);
        Assert.Contains("viewBox", graphic.Svg);
        Assert.True(graphic.Width > 0);
        Assert.True(graphic.Height > 0);
        Assert.True(graphic.Descent >= 0);
    }

    [Fact]
    public void TryRenderSvg_InvalidLatex_ReturnsNull()
    {
        Assert.Null(FormulaSvg.TryRender(@"\frac{a}{", display: true, 18, "#1f2328"));
    }

    [Fact]
    public void TryRenderPng_ProducesDecodableBitmap()
    {
        var bitmap = FormulaImage.TryRenderPng(@"E = mc^2", display: false, 15, "#1f2328", "#ffffff", 2);
        Assert.NotNull(bitmap);
        Assert.True(bitmap!.PixelWidth > 4);
        Assert.True(bitmap.PixelHeight > 4);
        Assert.Equal(0x89, bitmap.Png[0]);
        Assert.Equal("PN", System.Text.Encoding.ASCII.GetString(bitmap.Png, 1, 2));
        Assert.True(bitmap.Png.Length > 200);
    }

    [Fact]
    public void TryRenderPng_InvalidLatex_ReturnsNull()
    {
        Assert.Null(FormulaImage.TryRenderPng(@"\frac{a}{", display: true, 15, "#1f2328", "#ffffff", 2));
    }
}
