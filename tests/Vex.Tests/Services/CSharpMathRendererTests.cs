using AwAUI;
using AwAUI.Graphics;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class CSharpMathRendererTests
{
    [Fact]
    public void Layout_Fraction_ProducesPositiveEmMetrics()
    {
        var layout = CSharpMathRenderer.Instance.Layout(@"\frac{a}{b}+x^2", display: true, out var error);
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
        var layout = CSharpMathRenderer.Instance.Layout(latex, display: true, out var error);
        Assert.Null(error);
        Assert.NotNull(layout);
    }

    [Fact]
    public void Layout_InvalidLatex_ReturnsNullWithError()
    {
        var layout = CSharpMathRenderer.Instance.Layout(@"\frac{a}{", display: true, out var error);
        Assert.Null(layout);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Layout_InlineAndDisplay_DifferInMetrics()
    {
        var inline = CSharpMathRenderer.Instance.Layout(@"\sum_{i=1}^n", display: false, out _);
        var displayMode = CSharpMathRenderer.Instance.Layout(@"\sum_{i=1}^n", display: true, out _);
        Assert.NotNull(inline);
        Assert.NotNull(displayMode);
        Assert.NotEqual(inline!.Ascent, displayMode!.Ascent);
    }

    [Fact]
    public void Draw_EmitsCommandsIntoContext()
    {
        var layout = CSharpMathRenderer.Instance.Layout("x+y", display: true, out var error);
        Assert.Null(error);
        Assert.NotNull(layout);
        using var context = new DrawingContext();
        layout!.Draw(context, new Point(0, 0), 17, new SolidColorBrush(AwAUI.Color.Black));
        Assert.True(context.CommandByteLength > 0);
    }

    [Fact]
    public void Layout_IsSizeIndependent_WhicheverFontSizeRequested()
    {
        var first = CSharpMathRenderer.Instance.Layout(@"\frac{1}{2}", display: true, out _);
        var second = CSharpMathRenderer.Instance.Layout(@"\frac{1}{2}", display: true, out _);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.Width, second!.Width, 4);
        Assert.Equal(first.Ascent, second.Ascent, 4);
    }
}
