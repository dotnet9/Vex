using System.IO;
using Vex.Core.Export;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class PlatformCopyTests
{
    private static (string DocumentPath, string Body) WriteDocumentWithImage()
    {
        var directory = Path.Combine(Path.GetTempPath(), "vex-copy-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var documentPath = Path.Combine(directory, "doc.md");
        File.WriteAllText(documentPath, "# 标题\n\n![图](assets/pic.png)\n");
        Directory.CreateDirectory(Path.Combine(directory, "assets"));
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        File.WriteAllBytes(Path.Combine(directory, "assets", "pic.png"), png);
        return (documentPath, directory);
    }

    [Fact]
    public void BuildHtml_EmbedsLocalImagesAsDataUri()
    {
        var (documentPath, _) = WriteDocumentWithImage();
        var html = PlatformCopyService.BuildHtml(File.ReadAllText(documentPath), documentPath: documentPath);
        Assert.Contains("data:image/png;base64,", html);
        Assert.DoesNotContain("assets/pic.png", html);
        Directory.Delete(Path.GetDirectoryName(documentPath)!, recursive: true);
    }

    [Fact]
    public void BuildHtml_KeepsRemoteImages()
    {
        var html = PlatformCopyService.BuildHtml("![远端](https://example.com/pic.png)\n");
        Assert.Contains("https://example.com/pic.png", html);
        Assert.DoesNotContain("data:image", html);
    }

    [Fact]
    public void BuildHtml_ReplacesMermaidWithRasterizedImage()
    {
        const string mermaid = "flowchart LR\n  A --> B";
        var html = PlatformCopyService.BuildHtml(
            "```mermaid\n" + mermaid + "\n```\n",
            mermaidRasterizer: code => code.Contains("flowchart", StringComparison.Ordinal) ? "data:image/png;base64,AAAA" : null);
        Assert.Contains("data:image/png;base64,AAAA", html);
        Assert.DoesNotContain("language-mermaid", html);
    }

    [Fact]
    public void BuildHtml_KeepsMermaidWhenRasterizerFails()
    {
        const string mermaid = "flowchart LR\n  A --> B";
        var html = PlatformCopyService.BuildHtml(
            "```mermaid\n" + mermaid + "\n```\n",
            mermaidRasterizer: _ => null);
        Assert.Contains("language-mermaid", html);
    }

    [Fact]
    public void ExportService_MathBlock_CarriesLatexSpan()
    {
        var html = Vex.Core.Export.ExportService.RenderBodyHtml("$$\nE = mc^2\n$$\n");
        Assert.Contains("vex-math", html);
        Assert.Contains("data-latex", html);
        Assert.Contains("E = mc", html);
    }

    [Fact]
    public void BuildHtml_ReplacesMathSpanWithRasterizedImage()
    {
        var html = PlatformCopyService.BuildHtml(
            "公式：$E = mc^2$ 结束\n",
            mathRasterizer: latex => latex.Contains("mc", StringComparison.Ordinal) ? "data:image/png;base64,MMMM" : null);
        Assert.Contains("data:image/png;base64,MMMM", html);
        Assert.DoesNotContain("vex-math", html);
    }

    [Fact]
    public void SocialImageRaster_Mermaid_ReturnsDataUri()
    {
        var dataUri = Vex.Services.SocialImageRaster.MermaidToDataUri("flowchart LR\n  A --> B");
        Assert.NotNull(dataUri);
        Assert.StartsWith("data:image/png;base64,", dataUri);
    }

    [Fact]
    public void SocialImageRaster_Math_ReturnsDataUri()
    {
        var dataUri = Vex.Services.SocialImageRaster.MathToDataUri("E = mc^2");
        Assert.NotNull(dataUri);
        Assert.StartsWith("data:image/png;base64,", dataUri);
    }
}
