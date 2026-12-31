using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using AwAUI.Imaging;
using Vex.Export;
using Xunit;

namespace Lang.WorkbenchView.ExportTests;

public sealed class MarkdownDocumentExporterTests : IDisposable
{
    private readonly string _root;

    public MarkdownDocumentExporterTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-export-engine-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void ExportWord_WritesDocxFileOverFiveKilobytes()
    {
        var output = Path.Combine(_root, "sample.docx");

        MarkdownDocumentExporter.ExportMarkdown(SampleDocument(), ExportKind.Word, output);

        Assert.True(File.Exists(output));
        Assert.True(new FileInfo(output).Length > 5 * 1024, $"docx size {new FileInfo(output).Length}");
        Assert.Equal("PK", ReadHeader(output, 2));
    }

    [Fact]
    public void ExportPng_WritesPngFileOverTenKilobytes()
    {
        var output = Path.Combine(_root, "sample.png");

        MarkdownDocumentExporter.ExportMarkdown(SampleDocument(), ExportKind.Png, output);

        Assert.True(File.Exists(output));
        Assert.True(new FileInfo(output).Length > 10 * 1024, $"png size {new FileInfo(output).Length}");
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], ReadHeaderBytes(output, 4));
    }

    [Fact]
    public void ExportWord_WithWatermark_WritesHeaderPart()
    {
        var output = Path.Combine(_root, "watermark.docx");
        var watermark = new MarkdownWatermarkOptions("维刻水印", Opacity: 12, Size: 21, Weight: 400, Color: "#24766B");

        MarkdownDocumentExporter.ExportMarkdown(SampleDocument(), ExportKind.Word, watermark, output);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        Assert.True(archive.GetEntry("word/header1.xml") is not null, "watermark header part missing");
        var header = new StreamReader(archive.GetEntry("word/header1.xml")!.Open()).ReadToEnd();
        Assert.Contains("维刻水印", header);
        Assert.Contains("rotation:315", header);
    }

    [Fact]
    public void ExportWord_WithoutWatermark_OmitsHeaderPart()
    {
        var output = Path.Combine(_root, "plain.docx");

        MarkdownDocumentExporter.ExportMarkdown(SampleDocument(), ExportKind.Word, output);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        Assert.Null(archive.GetEntry("word/header1.xml"));
    }

    [Fact]
    public void ExportWord_WithEmptyMarkdown_WritesMinimalValidDocx()
    {
        var output = Path.Combine(_root, "empty.docx");

        MarkdownDocumentExporter.ExportMarkdown(string.Empty, ExportKind.Word, output);

        Assert.True(File.Exists(output));
        Assert.True(new FileInfo(output).Length > 0);
        Assert.Equal("PK", ReadHeader(output, 2));
    }

    [Fact]
    public void ExportPng_WithEmptyMarkdown_WritesValidPng()
    {
        var output = Path.Combine(_root, "empty.png");

        MarkdownDocumentExporter.ExportMarkdown(string.Empty, ExportKind.Png, output);

        Assert.True(File.Exists(output));
        Assert.True(new FileInfo(output).Length > 0);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], ReadHeaderBytes(output, 4));
    }

    [Fact]
    public void ExportMarkdown_WithNullMarkdown_TreatsAsEmptyDocument()
    {
        var output = Path.Combine(_root, "null.docx");

        MarkdownDocumentExporter.ExportMarkdown(null!, ExportKind.Word, output);

        Assert.True(File.Exists(output));
        Assert.Equal("PK", ReadHeader(output, 2));
    }

    [Fact]
    public void Export_WithBlankSavePath_ThrowsArgumentException()
    {
        var document = new MarkdownExportDocument("# t");

        Assert.Throws<ArgumentException>(() => MarkdownDocumentExporter.Export(document, ExportKind.Word, " "));
        Assert.Throws<ArgumentException>(() => MarkdownDocumentExporter.Export(document, ExportKind.Png, ""));
    }

    [Fact]
    public void ExportPdf_PaginatesAllRowsAndWritesValidObjectOffsets()
    {
        var output = Path.Combine(_root, "long.pdf");
        var markdown = string.Join("\n\n", Enumerable.Range(1, 55).Select(n => $"## 第 {n} 节\n\n正文 {n}"));
        MarkdownDocumentExporter.ExportMarkdown(markdown, ExportKind.Pdf, output);
        var bytes = File.ReadAllBytes(output);
        var pdf = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF-1.4\n", pdf);
        Assert.Contains("/ToUnicode ", pdf);
        Assert.Contains("<6B63>", pdf);
        Assert.Contains("3 Tr", pdf);
        Assert.Contains("> Tj", pdf);
        Assert.EndsWith("%%EOF\n", pdf);
        var xref = int.Parse(Regex.Match(pdf, @"startxref\n(\d+)").Groups[1].Value);
        Assert.StartsWith("xref\n", pdf[xref..]);
        var id = 1;
        foreach (Match reference in Regex.Matches(pdf[xref..], @"(\d{10}) 00000 n "))
            Assert.StartsWith($"{id++} 0 obj\n", pdf[int.Parse(reference.Groups[1].Value)..]);
        var pages = Regex.Matches(pdf, @"/Width (\d+) /Height (\d+) [^\n]+ /Length (\d+) >>\nstream\n");
        Assert.True(pages.Count > 2);
        Assert.Contains($"/Count {pages.Count} ", pdf);
        var totalRows = 0;
        foreach (Match page in pages)
        {
            var rows = int.Parse(page.Groups[2].Value);
            Assert.InRange(rows, 1, 1280);
            using var stream = new MemoryStream(bytes, page.Index + page.Length, int.Parse(page.Groups[3].Value));
            using var zlib = new ZLibStream(stream, CompressionMode.Decompress);
            using var pixels = new MemoryStream();
            zlib.CopyTo(pixels);
            Assert.Equal(rows * int.Parse(page.Groups[1].Value) * 3, pixels.Length);
            totalRows += rows;
        }
        var png = Path.Combine(_root, "long.png");
        MarkdownDocumentExporter.ExportMarkdown(markdown, ExportKind.Png, png);
        using var image = PngCodec.Load(png);
        Assert.InRange(image.Height - totalRows, 0, 80);
    }

    [Fact]
    public void ExportPng_RendersRelativeImageAtFractionalScale()
    {
        var source = Path.Combine(_root, "文档.md");
        var output = Path.Combine(_root, "result.png");
        using var sample = new AwAUI.Graphics.Bitmap(new AwAUI.PixelSize(100, 80), AwAUI.Graphics.PixelFormat.Bgra8888);
        for (var y = 0; y < sample.Height; y++)
            for (var x = 0; x < sample.Width; x++)
            {
                sample.GetRow(y)[4 * x + 1] = 255;
                sample.GetRow(y)[4 * x + 3] = 255;
            }
        PngCodec.Save(sample, Path.Combine(_root, "示例.png"));
        var body = string.Join("\n\n", Enumerable.Repeat("正文", 60)) + "\n\n![示例](示例.png)";
        MarkdownDocumentExporter.ExportPng(new MarkdownExportDocument(body, source), output,
            options: new MarkdownPngExportOptions(500, 320, 1.25));
        using var image = PngCodec.Load(output);
        Assert.Equal(625, image.Width);
        Assert.True(image.Height > 1000);
        Assert.Contains(Enumerable.Range(image.Height - 180, 180), y =>
            image.GetRow(y)[240] == 0 && image.GetRow(y)[241] == 255 && image.GetRow(y)[242] == 0);
    }

    [Fact]
    public void ExportPng_OversizedCanvasPreservesPreviousOutput()
    {
        var output = Path.Combine(_root, "existing.png");
        File.WriteAllText(output, "existing");
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkdownDocumentExporter.ExportPng(
            new MarkdownExportDocument("text"), output, options: new MarkdownPngExportOptions(8192, 8192, 4)));
        Assert.Equal("existing", File.ReadAllText(output));
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void Export_WithHtmlKind_ThrowsNotSupported()
    {
        var document = new MarkdownExportDocument("# t");

        Assert.Throws<NotSupportedException>(() => MarkdownDocumentExporter.Export(document, ExportKind.Html, "out.html"));
    }

    [Fact]
    public void Export_WithUnknownKind_ThrowsArgumentOutOfRange()
    {
        var document = new MarkdownExportDocument("# t");

        Assert.Throws<ArgumentOutOfRangeException>(() => MarkdownDocumentExporter.Export(document, (ExportKind)999, "out.bin"));
    }

    [Fact]
    public void ExportWord_InvalidXmlPreservesPreviousOutput()
    {
        var output = Path.Combine(_root, "existing.docx");
        File.WriteAllText(output, "existing");
        Assert.Throws<ArgumentException>(() =>
            MarkdownDocumentExporter.ExportMarkdown("invalid\u0001text", ExportKind.Word, output));
        Assert.Equal("existing", File.ReadAllText(output));
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void ExportWord_WithTheme_WritesValidDocx()
    {
        var output = Path.Combine(_root, "themed.docx");

        MarkdownDocumentExporter.ExportMarkdown(SampleDocument(), ExportKind.Word, "inkblack", output);

        Assert.True(File.Exists(output));
        Assert.Equal("PK", ReadHeader(output, 2));
    }

    private static string SampleDocument()
    {
        var builder = new StringBuilder();
        builder.AppendLine("# 导出引擎移植验证");
        builder.AppendLine();
        builder.AppendLine("这是一份用于验证 **Word** 与 *PNG* 导出引擎的示例文档，包含标题、粗体、斜体、列表、表格与中文段落。");
        builder.AppendLine();
        builder.AppendLine("## 列表");
        builder.AppendLine();
        builder.AppendLine("- 第一个要点");
        builder.AppendLine("- 第二个要点，包含 `内联代码` 片段");
        builder.AppendLine("- 第三个要点");
        builder.AppendLine();
        builder.AppendLine("1. 有序项一");
        builder.AppendLine("2. 有序项二");
        builder.AppendLine();
        builder.AppendLine("- [x] 已完成任务");
        builder.AppendLine("- [ ] 待办任务");
        builder.AppendLine();
        builder.AppendLine("## 表格");
        builder.AppendLine();
        builder.AppendLine("| 模块 | 状态 | 说明 |");
        builder.AppendLine("| --- | --- | --- |");
        builder.AppendLine("| Word | 完成 | OpenXML 打包 |");
        builder.AppendLine("| PNG | 完成 | 无头渲染管线 |");
        builder.AppendLine("| PDF | 图像 | A4 分页 |");
        builder.AppendLine();
        builder.AppendLine("> 引用块：导出行为与输入输出语义保持一致。");
        builder.AppendLine();
        builder.AppendLine("```csharp");
        builder.AppendLine("var answer = 42;");
        builder.AppendLine("Console.WriteLine($\"answer = {answer}\");");
        builder.AppendLine("```");
        builder.AppendLine();
        builder.AppendLine("[链接](https://example.com/page) 与 ~~删除线~~ 文本。");
        builder.AppendLine();
        builder.AppendLine("### 章节正文");
        builder.AppendLine();
        for (var section = 1; section <= 48; section++)
        {
            builder.AppendLine($"#### 小节 {section}");
            builder.AppendLine();
            builder.AppendLine($"小节 {section} 的正文段落。导出引擎会解析 Markdown 抽象语法树，将块级元素与行内元素分别映射为 Word 文档元素或渲染帧，并保持一致的排版语义。段落中混排中文与 English words，并包含 **加粗**、*斜体*、`行内代码`、[链接](https://example.com/item/{section}) 与 ~~删除线~~ 片段。");
            builder.AppendLine();
            builder.AppendLine("> 引用：小节 " + section + " 的补充说明文字，用于验证引用块在导出文档中的边框与底纹样式。");
            builder.AppendLine();
            builder.AppendLine($"| 列 A{section} | 列 B{section} | 列 C{section} |");
            builder.AppendLine("| --- | --- | --- |");
            builder.AppendLine($"| {section}-1 | {section}-2 | {section}-3 |");
            builder.AppendLine($"| 数据甲{section} | 数据乙{section} | 数据丙{section} |");
            builder.AppendLine();
            builder.AppendLine($"1. 步骤 {section}.1");
            builder.AppendLine($"2. 步骤 {section}.2");
            builder.AppendLine($"3. 步骤 {section}.3");
            builder.AppendLine();
            builder.AppendLine("- 清单甲 " + section);
            builder.AppendLine("- 清单乙 " + section);
            builder.AppendLine();
            builder.AppendLine("```text");
            builder.AppendLine($"section {section}: ok");
            builder.AppendLine("```");
            builder.AppendLine();
        }

        builder.AppendLine("---");
        builder.AppendLine();
        builder.AppendLine("文档结束。");
        return builder.ToString();
    }

    private static string ReadHeader(string path, int length)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[length];
        var read = stream.Read(buffer, 0, buffer.Length);
        return Encoding.ASCII.GetString(buffer, 0, read);
    }

    private static byte[] ReadHeaderBytes(string path, int length)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[length];
        var read = stream.Read(buffer, 0, buffer.Length);
        return buffer[..read];
    }

    private const string TinyPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [Fact]
    public void ExportDocx_EmbedsMermaidRasterFromProvider()
    {
        var originalProvider = MarkdownDocumentExporter.MermaidImageProvider;
        try
        {
            MarkdownDocumentExporter.MermaidImageProvider = code => new ExportRasterImage(Convert.FromBase64String(TinyPngBase64), 120, 60);
            var output = Path.Combine(_root, "diagram.docx");
            MarkdownDocumentExporter.ExportMarkdown("# 图\n\n```mermaid\nflowchart LR\n A --> B\n```\n", ExportKind.Word, output);

            using var archive = ZipFile.OpenRead(output);
            Assert.Contains(archive.Entries, entry => entry.FullName.StartsWith("word/media/image", StringComparison.Ordinal));
        }
        finally
        {
            MarkdownDocumentExporter.MermaidImageProvider = originalProvider;
        }
    }

    [Fact]
    public void ExportDocx_MermaidWithoutProviderKeepsCodeBlock()
    {
        var originalProvider = MarkdownDocumentExporter.MermaidImageProvider;
        try
        {
            MarkdownDocumentExporter.MermaidImageProvider = null;
            var output = Path.Combine(_root, "plain.docx");
            MarkdownDocumentExporter.ExportMarkdown("```mermaid\nflowchart LR\n A --> B\n```\n", ExportKind.Word, output);

            using var archive = ZipFile.OpenRead(output);
            Assert.DoesNotContain(archive.Entries, entry => entry.FullName.StartsWith("word/media/", StringComparison.Ordinal));
        }
        finally
        {
            MarkdownDocumentExporter.MermaidImageProvider = originalProvider;
        }
    }
}
