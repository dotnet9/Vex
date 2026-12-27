using System.Text.RegularExpressions;
using Vex.Core.Export;
using Vex.Export;
using Xunit;

namespace Vex.Core.Tests;

public sealed class ExportMathHtmlTests : IDisposable
{
    private readonly string _root;

    public ExportMathHtmlTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-export-math-html-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void RenderBodyHtml_DisplayMath_EmbedsSelfContainedSvg()
    {
        var html = ExportService.RenderBodyHtml("$$\\sqrt{2}$$\n");
        Assert.Contains("<svg", html);
        Assert.Contains("<path", html);
        Assert.Contains("viewBox", html);
        Assert.Contains("data-latex=\"\\sqrt{2}\"", html);
        Assert.Contains("display:block", html);
        Assert.Contains("text-align:center", html);
        Assert.DoesNotContain(">\\sqrt{2}</span>", html);
    }

    [Fact]
    public void RenderBodyHtml_InlineMath_AlignsBaseline()
    {
        var html = ExportService.RenderBodyHtml("值 $E=mc^2$ 结束\n");
        Assert.Contains("<svg", html);
        Assert.Contains("data-latex=\"E=mc^2\"", html);
        Assert.Matches(new Regex("display:inline-block;vertical-align:-[0-9.]+px"), html);
        Assert.DoesNotContain(">E=mc^2</span>", html);
    }

    [Fact]
    public void RenderBodyHtml_InvalidLatex_FallsBackToSourceSpan()
    {
        var html = ExportService.RenderBodyHtml("$$\\frac{a}{$$\n");
        Assert.DoesNotContain("<svg", html);
        Assert.Contains("vex-math", html);
        Assert.Contains("\\frac{a}{", html);
    }

    [Fact]
    public void ExportPrintAsync_UsesThemeColorsForFormula()
    {
        var output = Path.Combine(_root, "print.html");
        var style = MarkdownExportStyle.Resolve("inkblack", null);
        ExportService.ExportPrintAsync(new MarkdownExportDocument("$$E=mc^2$$\n"), output, "标题", "页脚", style: style)
            .GetAwaiter().GetResult();
        var html = File.ReadAllText(output);
        Assert.Contains("<svg", html);
        Assert.Contains("fill=\"#E5E7EB\"", html);
    }

    [Fact]
    public void RenderBodyHtml_MathKeepsLatexOnlyInAttributes()
    {
        var html = ExportService.RenderBodyHtml("$x+y$\n");
        var withoutAttributes = Regex.Replace(html, "(data-latex|aria-label)=\"[^\"]*\"", string.Empty);
        Assert.DoesNotContain("x+y", withoutAttributes);
    }
}
