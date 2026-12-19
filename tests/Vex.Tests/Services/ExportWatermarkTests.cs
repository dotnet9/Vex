using Vex.Core.Export;
using Vex.Export;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ExportWatermarkTests : IDisposable
{
    private static readonly MarkdownWatermarkOptions Watermark = new("Confidential", 24, 30, 700, "#24766B");

    private readonly string _root;

    public ExportWatermarkTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-watermark-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ExportHtml_WithWatermark_InlinesTextAndStyle()
    {
        var output = Path.Combine(_root, "marked.html");

        await ExportService.ExportAsync(new MarkdownExportDocument("# 标题\n\n正文。"), "html", output, null, null, Watermark);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("vex-watermark", html);
        Assert.Contains("Confidential", html);
        Assert.Contains("rgba(36,118,107,0.24)", html);
        Assert.Contains("font-size:30px", html);
        Assert.Contains("font-weight:700", html);
        Assert.Contains("rotate(-24deg)", html);
        Assert.Contains("position:fixed", html);
    }

    [Fact]
    public async Task ExportHtml_WithoutWatermark_OmitsLayer()
    {
        var output = Path.Combine(_root, "plain.html");

        await ExportService.ExportAsync(new MarkdownExportDocument("# 标题\n\n正文。"), "html", output);

        var html = await File.ReadAllTextAsync(output);
        Assert.DoesNotContain("vex-watermark", html);
        Assert.DoesNotContain("rotate(-24deg)", html);
    }

    [Fact]
    public async Task ExportHtml_BlankWatermarkText_OmitsLayer()
    {
        var output = Path.Combine(_root, "blank.html");

        await ExportService.ExportAsync(new MarkdownExportDocument("正文。"), "html", output, null, null, Watermark with { Text = "   " });

        var html = await File.ReadAllTextAsync(output);
        Assert.DoesNotContain("vex-watermark", html);
    }

    [Fact]
    public void TextStyle_ClampsInvalidValues()
    {
        var style = new MarkdownWatermarkOptions("X", 80, 99, 350, "red").TextStyle();

        Assert.Contains("rgba(36,118,107,0.5)", style);
        Assert.Contains("font-size:36px", style);
        Assert.Contains("font-weight:400", style);
    }

    [Fact]
    public async Task ExportPng_WithWatermark_DiffersFromPlainRender()
    {
        var plain = Path.Combine(_root, "plain.png");
        var marked = Path.Combine(_root, "marked.png");
        var options = new MarkdownPngExportOptions { Width = 480, Height = 640, TrimToContent = false };

        MarkdownDocumentExporter.ExportPng(new MarkdownExportDocument("# 标题\n\n正文。"), plain, null, options);
        MarkdownDocumentExporter.ExportPng(new MarkdownExportDocument("# 标题\n\n正文。"), marked, null, options, Watermark);

        Assert.True(new FileInfo(plain).Length > 0);
        Assert.NotEqual(await File.ReadAllBytesAsync(plain), await File.ReadAllBytesAsync(marked));
    }

    [Fact]
    public async Task ExportPdf_WithWatermark_DiffersFromPlainRender()
    {
        var plain = Path.Combine(_root, "plain.pdf");
        var marked = Path.Combine(_root, "marked.pdf");

        await ExportService.ExportAsync(new MarkdownExportDocument("# 标题\n\n正文。"), "pdf", plain);
        await ExportService.ExportAsync(new MarkdownExportDocument("# 标题\n\n正文。"), "pdf", marked, null, null, Watermark);

        Assert.True(new FileInfo(marked).Length > 0);
        Assert.NotEqual(await File.ReadAllBytesAsync(plain), await File.ReadAllBytesAsync(marked));
    }
}
