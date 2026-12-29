using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Vex.Core.Import;
using Xunit;

namespace Vex.Tests.Services;

public sealed class DocumentImportConverterTests
{
    [Fact]
    public void FromWord_HeadingAndParagraphs_BecomeMarkdown()
    {
        var xml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>
            <w:p><w:pPr><w:pStyle w:val="Heading1"/></w:pPr><w:r><w:t>Chapter One</w:t></w:r></w:p>
            <w:p><w:r><w:t xml:space="preserve">Hello </w:t></w:r><w:r><w:t>World</w:t></w:r></w:p>
            <w:p><w:r><w:t xml:space="preserve">  </w:t></w:r></w:p>
            <w:p><w:pPr><w:pStyle w:val="Heading2"/></w:pPr><w:r><w:t>Sub Section</w:t></w:r></w:p>
            </w:body></w:document>
            """;
        var markdown = DocumentImportConverter.FromWord(new MemoryStream(CreateDocx(xml)));
        Assert.Contains("# Chapter One", markdown);
        Assert.Contains("Hello World", markdown);
        Assert.Contains("## Sub Section", markdown);
        Assert.EndsWith("\n", markdown);
        Assert.DoesNotContain("w:p", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void FromWord_BlankParagraphBetweenText_ProducesEmptyLine()
    {
        var xml = """
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>
            <w:p><w:r><w:t>First</w:t></w:r></w:p>
            <w:p><w:r><w:t>   </w:t></w:r></w:p>
            <w:p><w:r><w:t>Second</w:t></w:r></w:p>
            </w:body></w:document>
            """;
        var markdown = DocumentImportConverter.FromWord(new MemoryStream(CreateDocx(xml)));
        Assert.Contains("First\n\nSecond", markdown);
    }

    [Fact]
    public void FromWord_MissingDocumentEntry_Throws()
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("other/notes.xml");
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write("<nothing/>");
        }
        Assert.Throws<InvalidDataException>(() =>
            DocumentImportConverter.FromWord(new MemoryStream(output.ToArray())));
    }

    [Fact]
    public void FromPdf_TextPage_IsExtracted()
    {
        var pdf = DocumentImportConverter.FromPdf(new MemoryStream(CreatePdf("Hello Import")));
        Assert.Contains("Hello Import", pdf);
        Assert.EndsWith("\n", pdf);
    }

    [Fact]
    public void FromPdf_MultiplePages_KeepOrder()
    {
        using var output = new MemoryStream();
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4, isPortrait: true).AddText("Alpha Page", 12, new PdfPoint(25, 770), font);
        builder.AddPage(PageSize.A4, isPortrait: true).AddText("Beta Page", 12, new PdfPoint(25, 770), font);
        var markdown = DocumentImportConverter.FromPdf(new MemoryStream(builder.Build()));
        Assert.Contains("Alpha Page", markdown);
        Assert.Contains("Beta Page", markdown);
        Assert.True(markdown.IndexOf("Alpha Page", StringComparison.Ordinal) < markdown.IndexOf("Beta Page", StringComparison.Ordinal));
    }

    [Fact]
    public void FromPdf_BlankDocument_ReturnsWhitespace()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4, isPortrait: true);
        var markdown = DocumentImportConverter.FromPdf(new MemoryStream(builder.Build()));
        Assert.True(string.IsNullOrWhiteSpace(markdown));
    }

    private static byte[] CreateDocx(string documentXml)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("word/document.xml");
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(documentXml);
        }
        return output.ToArray();
    }

    private static byte[] CreatePdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4, isPortrait: true).AddText(text, 12, new PdfPoint(25, 770), font);
        return builder.Build();
    }
}
