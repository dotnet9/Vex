using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using AwAUI.Imaging;
using Vex.Export;
using Xunit;

namespace Lang.WorkbenchView.ExportTests;

public sealed class MathExportTests : IDisposable
{
    private readonly string _root;

    public MathExportTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-export-math-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void ExportPng_DisplayFormula_RendersLayoutNotSourceText()
    {
        var output = Path.Combine(_root, "math.png");
        MarkdownDocumentExporter.ExportMarkdown("正文标记行。\n\n$$\\sqrt{2}$$\n", ExportKind.Png, output);
        using var image = PngCodec.Load(output);
        var band = FindLastInkBand(image);
        Assert.True(band is not null, "formula ink missing");
        var (top, bottom, left, right) = band.Value;
        var height = bottom - top + 1;
        var width = right - left + 1;
        Assert.True(height >= 15, $"formula band too short: {height}px (source-text fallback or clipped render)");
        var aspect = width / (double)height;
        Assert.InRange(aspect, 0.7, 2.4);
    }

    [Fact]
    public void ExportPng_FormulaBitmapStaysInsideCanvas()
    {
        var output = Path.Combine(_root, "math2.png");
        MarkdownDocumentExporter.ExportMarkdown("$$\\frac{a}{b}+\\sum_{i=1}^{n}i$$\n", ExportKind.Png, output);
        using var image = PngCodec.Load(output);
        var band = FindLastInkBand(image);
        Assert.True(band is not null, "formula ink missing");
        Assert.True(band.Value.bottom < image.Height - 1, "formula ink touches bottom edge");
    }

    [Fact]
    public void ExportPdf_FormulaDrawnAsGraphicsWithoutLatexText()
    {
        var output = Path.Combine(_root, "math.pdf");
        MarkdownDocumentExporter.ExportMarkdown("前置文字\n\n$$\\sqrt{2}$$\n\n后记\n", ExportKind.Pdf, output);
        using var document = UglyToad.PdfPig.PdfDocument.Open(output);
        var page = document.GetPage(1);
        Assert.Contains("前置文字", page.Text);
        Assert.Contains("后记", page.Text);
        Assert.DoesNotContain("\\sqrt", page.Text);
        Assert.DoesNotContain("{2}", page.Text);
        Assert.True(CountDarkPixels(output) > 40, "formula ink missing from page image");
    }

    [Fact]
    public void ExportWord_BlockAndInlineMath_LandAsImages()
    {
        var output = Path.Combine(_root, "math.docx");
        MarkdownDocumentExporter.ExportMarkdown("行前 $E=mc^2$ 行后\n\n$$\\int_0^1 x\\,dx$$\n", ExportKind.Word, output);
        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        var media = archive.Entries
            .Where(entry => entry.FullName.StartsWith("word/media/", StringComparison.Ordinal))
            .Select(entry => entry.FullName)
            .ToList();
        Assert.True(media.Count >= 2, $"formula images missing: {string.Join(",", media)}");
        foreach (var name in media)
        {
            Assert.EndsWith(".png", name, StringComparison.Ordinal);
        }

        var xml = ReadEntry(archive, "word/document.xml");
        Assert.Equal(2, Regex.Count(xml, "<w:drawing>"));
        Assert.Contains("jc w:val=\"center\"", xml);
        Assert.DoesNotContain("E=mc^2</w:t>", xml);
        Assert.DoesNotContain("\\int_0^1 x\\,dx</w:t>", xml);
        foreach (var name in media)
        {
            using var stream = archive.GetEntry(name)!.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            using var bitmap = ImageDecoder.Decode(memory.ToArray());
            Assert.NotNull(bitmap);
            Assert.True(bitmap!.Width > 4 && bitmap.Height > 4);
        }
    }

    [Fact]
    public void ExportWord_InvalidLatex_FallsBackToSourceText()
    {
        var output = Path.Combine(_root, "fallback.docx");
        MarkdownDocumentExporter.ExportMarkdown("$$\\frac{a}{$$\n", ExportKind.Word, output);
        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        var xml = ReadEntry(archive, "word/document.xml");
        Assert.DoesNotContain("<w:drawing>", xml);
        Assert.Contains("\\frac{a}{", xml);
    }

    [Fact]
    public void FormulaImage_RepeatedLatex_RendersConsistentBitmaps()
    {
        var first = Vex.FormulaMath.FormulaImage.TryRenderPng("\\sqrt{2}", display: true, 17.25, "#1f2328", "#ffffff", 2);
        var second = Vex.FormulaMath.FormulaImage.TryRenderPng("\\sqrt{2}", display: true, 17.25, "#1f2328", "#ffffff", 2);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.PixelWidth, second!.PixelWidth);
        Assert.Equal(first.PixelHeight, second.PixelHeight);
        Assert.Equal(first.Png.Length, second.Png.Length);
    }

    private static (int top, int bottom, int left, int right)? FindLastInkBand(AwAUI.Graphics.Bitmap image)
    {
        var width = image.Width;
        var lastTop = -1;
        var lastBottom = -1;
        for (var y = image.Height - 1; y >= 0; y--)
        {
            var row = image.GetRow(y);
            var hasInk = false;
            for (var x = 0; x < width; x++)
            {
                if (row[4 * x] < 128 || row[4 * x + 1] < 128 || row[4 * x + 2] < 128)
                {
                    hasInk = true;
                    break;
                }
            }
            if (hasInk)
            {
                if (lastBottom < 0) lastBottom = y;
                lastTop = y;
            }
            else if (lastBottom >= 0 && lastBottom - lastTop >= 2)
            {
                break;
            }
            else if (lastBottom >= 0)
            {
                lastBottom = -1;
                lastTop = -1;
            }
        }
        if (lastBottom < 0) return null;
        var left = width;
        var right = -1;
        for (var y = lastTop; y <= lastBottom; y++)
        {
            var row = image.GetRow(y);
            for (var x = 0; x < width; x++)
            {
                if (row[4 * x] < 128 || row[4 * x + 1] < 128 || row[4 * x + 2] < 128)
                {
                    if (x < left) left = x;
                    if (x > right) right = x;
                }
            }
        }
        return (lastTop, lastBottom, left, right);
    }

    private static long CountDarkPixels(string pdfPath)
    {
        var bytes = File.ReadAllBytes(pdfPath);
        var pdf = Encoding.Latin1.GetString(bytes);
        long dark = 0;
        foreach (Match page in Regex.Matches(pdf, @"/Width (\d+) /Height (\d+) [^\n]+ /Length (\d+) >>\nstream\n"))
        {
            using var stream = new MemoryStream(bytes, page.Index + page.Length, int.Parse(page.Groups[3].Value));
            using var zlib = new ZLibStream(stream, CompressionMode.Decompress);
            var buffer = new byte[4096];
            int read;
            while ((read = zlib.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i + 2 < read; i += 3)
                {
                    if (buffer[i] < 128) dark++;
                }
            }
        }
        return dark;
    }

    private static string ReadEntry(ZipArchive archive, string path)
    {
        using var stream = archive.GetEntry(path)!.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
