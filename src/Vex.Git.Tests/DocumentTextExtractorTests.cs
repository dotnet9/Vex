using Xunit;

namespace Vex.Git.Tests;

/// <summary>
/// 办公文档文本提取：docx 段落顺序/标题样式/实体解码/表格段落，xlsx 共享串与列空档，
/// pptx 页序排序，pdf 页文本；损坏包回落 null；不可 Seek 流自动缓冲。
/// </summary>
public sealed class DocumentTextExtractorTests
{
    [Fact]
    public void Docx_PreservesOrderHeadingsAndEntities()
    {
        var bytes = TestDocumentFactory.Docx(
            ("Heading1", "标题一"),
            (null, "Hello &amp; &lt;tag&gt;"),
            (null, string.Empty),
            ("Heading3", "小节"));

        var text = DocumentTextExtractor.TryExtract(new MemoryStream(bytes), "sample.docx");

        Assert.NotNull(text);
        Assert.Equal("# 标题一\nHello & <tag>\n\n### 小节\n", text);
    }

    [Fact]
    public void Docx_TableParagraphsFollowDocumentOrder()
    {
        var bytes = TestDocumentFactory.DocxWithTable("cell-A", "cell-B");

        var text = DocumentTextExtractor.TryExtract(new MemoryStream(bytes), "sample.docx");

        Assert.NotNull(text);
        Assert.Equal("cell-A\ncell-B\n", text);
    }

    [Fact]
    public void Xlsx_ResolvesSharedStringsAndColumnGaps()
    {
        var bytes = TestDocumentFactory.Xlsx();

        var text = DocumentTextExtractor.TryExtract(new MemoryStream(bytes), "book.xlsx");

        Assert.NotNull(text);
        Assert.Equal("# Sheet1\nAlpha\t\t123\nInline\n\n# Data\n", text);
    }

    [Fact]
    public void Pptx_OrdersSlidesByNumber_RegardlessOfEntryOrder()
    {
        var bytes = TestDocumentFactory.Pptx((2, ["第二页"]), (1, ["第一页", "第一页补充"]));

        var text = DocumentTextExtractor.TryExtract(new MemoryStream(bytes), "deck.pptx");

        Assert.NotNull(text);
        Assert.Equal("## Slide 1\n第一页\n第一页补充\n\n## Slide 2\n第二页\n", text);
    }

    [Fact]
    public void Pdf_ExtractsPageText()
    {
        var bytes = TestDocumentFactory.MinimalPdf("Hello PDF");

        var text = DocumentTextExtractor.TryExtract(new MemoryStream(bytes), "doc.pdf");

        Assert.NotNull(text);
        Assert.Contains("Hello PDF", text);
    }

    [Theory]
    [InlineData("sample.docx")]
    [InlineData("book.xlsx")]
    [InlineData("deck.pptx")]
    [InlineData("doc.pdf")]
    public void CorruptPackages_ReturnNull(string path)
    {
        byte[] garbage = [(byte)0x50, 0x4b, 0x03, 0x04, 0x00, 0x01, 0x02, 0x03]; // 伪 PK 头的坏字节

        Assert.Null(DocumentTextExtractor.TryExtract(new MemoryStream(garbage), path));
    }

    [Fact]
    public void ZipWithoutMainPart_ReturnsNull()
    {
        // 合法 zip 但缺 word/document.xml
        using var output = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(output, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            var entry = archive.CreateEntry("other.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("no document here");
        }
        Assert.Null(DocumentTextExtractor.TryExtract(new MemoryStream(output.ToArray()), "sample.docx"));
    }

    [Fact]
    public void NonSeekableStream_IsBufferedAndExtracted()
    {
        var bytes = TestDocumentFactory.Docx((null, "流内容"));

        var text = DocumentTextExtractor.TryExtract(new NonSeekableStream(new MemoryStream(bytes)), "sample.docx");

        Assert.NotNull(text);
        Assert.Contains("流内容", text);
    }

    [Theory]
    [InlineData("a.docx", true)]
    [InlineData("b.XLSX", true)]
    [InlineData("c.pptx", true)]
    [InlineData("d.pdf", true)]
    [InlineData("e.doc", false)]
    [InlineData("f.md", false)]
    [InlineData("g.docx.bak", false)]
    public void IsConvertiblePath_ChecksExtension(string path, bool expected)
    {
        Assert.Equal(expected, DocumentTextExtractor.IsConvertiblePath(path));
    }

    /// <summary>只读且不可 Seek 的测试流（模拟部分管道流）。</summary>
    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanSeek => false;
        public override bool CanRead => true;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => inner.Position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
