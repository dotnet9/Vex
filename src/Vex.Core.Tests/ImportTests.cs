using System.IO.Compression;
using System.Text;
using Vex.Core.Import;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class DocxToMarkdownTests
{
    private const string HeadingParagraph = """<w:p><w:pPr><w:pStyle w:val="Heading2"/></w:pPr><w:r><w:t>章节</w:t></w:r></w:p>""";

    private const string StyledParagraph = """<w:p><w:r><w:rPr><w:b/></w:rPr><w:t>加粗</w:t></w:r><w:r><w:rPr><w:i/></w:rPr><w:t>斜体</w:t></w:r><w:r><w:t>正文</w:t></w:r></w:p>""";

    private const string ListParagraphs = """
        <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/></w:numPr></w:pPr><w:r><w:t>第一项</w:t></w:r></w:p>
        <w:p><w:pPr><w:numPr><w:ilvl w:val="1"/></w:numPr></w:pPr><w:r><w:t>嵌套项</w:t></w:r></w:p>
        <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/></w:numPr></w:pPr><w:r><w:t>第二项</w:t></w:r></w:p>
        """;

    private const string TableXml = """
        <w:tbl>
          <w:tr><w:tc><w:p><w:r><w:t>甲</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>乙</w:t></w:r></w:p></w:tc></w:tr>
          <w:tr><w:tc><w:p><w:r><w:t>一|二</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>丙</w:t></w:r></w:p></w:tc></w:tr>
        </w:tbl>
        """;

    private const string LinkParagraph = """
        <w:p><w:hyperlink r:id="rIdLink"><w:r><w:t>站点</w:t></w:r></w:hyperlink></w:p>
        """;

    private const string LinkRels = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rIdLink" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.com" TargetMode="External"/>
        </Relationships>
        """;

    private const string ImageParagraph = """
        <w:p><w:r><w:drawing><a:graphic><a:graphicData><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:blipFill><a:blip r:embed="rIdImage1"/></pic:blipFill></pic:pic></a:graphicData></a:graphic></w:drawing></w:r></w:p>
        """;

    private const string ImageRels = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rIdImage1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/picture.png"/>
        </Relationships>
        """;

    private static byte[] BuildDocx(string bodyXml, string? relsXml = null, params (string Name, byte[] Bytes)[] media)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            Put(archive, "word/document.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" +
                "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"" +
                " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"" +
                " xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\">\n<w:body>" + bodyXml + "</w:body></w:document>");
            Put(archive, "word/_rels/document.xml.rels", relsXml ?? """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"/>
                """);
            foreach (var (name, bytes) in media)
            {
                Put(archive, "word/media/" + name, bytes);
            }
        }
        return memory.ToArray();
    }

    private static void Put(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes(content));
    }

    private static void Put(ZipArchive archive, string path, byte[] bytes)
    {
        var entry = archive.CreateEntry(path);
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static byte[] TinyPng => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [Fact]
    public void Convert_MapsHeadingAndStyledRuns()
    {
        var result = DocxToMarkdown.Convert(BuildDocx(HeadingParagraph + StyledParagraph));
        Assert.Equal("## 章节\n\n**加粗***斜体*正文", result.Markdown);
    }

    [Fact]
    public void Convert_RendersListNesting()
    {
        var result = DocxToMarkdown.Convert(BuildDocx(ListParagraphs));
        Assert.Contains("- 第一项", result.Markdown, StringComparison.Ordinal);
        Assert.Contains("  - 嵌套项", result.Markdown, StringComparison.Ordinal);
        Assert.Contains("- 第二项", result.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Convert_RendersTableWithEscapedPipe()
    {
        var result = DocxToMarkdown.Convert(BuildDocx(TableXml));
        Assert.Contains("| 甲 | 乙 |", result.Markdown, StringComparison.Ordinal);
        Assert.Contains("| --- | --- |", result.Markdown, StringComparison.Ordinal);
        Assert.Contains("一\\|二", result.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Convert_RendersExternalHyperlink()
    {
        var result = DocxToMarkdown.Convert(BuildDocx(LinkParagraph, LinkRels));
        Assert.Contains("[站点](https://example.com)", result.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Convert_ExtractsImageWithPlaceholder()
    {
        var result = DocxToMarkdown.Convert(BuildDocx(ImageParagraph, ImageRels, ("picture.png", TinyPng)));
        Assert.Contains("{{vex-import-image:0}}", result.Markdown, StringComparison.Ordinal);
        var image = Assert.Single(result.Images);
        Assert.Equal("picture.png", image.FileName);
        Assert.Equal(TinyPng, image.Bytes);
        Assert.Equal(0, result.SkippedImages);
    }

    [Fact]
    public void Convert_ReusesSameRelationshipPlaceholder()
    {
        var body = ImageParagraph + ImageParagraph;
        var result = DocxToMarkdown.Convert(BuildDocx(body, ImageRels, ("picture.png", TinyPng)));
        Assert.Equal(2, result.Markdown.Split("{{vex-import-image:0}}").Length - 1);
        Assert.Single(result.Images);
    }

    [Fact]
    public void Convert_CountsUnsupportedImageFormatsAsSkipped()
    {
        const string emfParagraph = """<w:p><w:r><w:drawing><a:graphic><a:graphicData><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:blipFill><a:blip r:embed="rIdEmf"/></pic:blipFill></pic:pic></a:graphicData></a:graphic></w:drawing></w:r></w:p>""";
        const string emfRels = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rIdEmf" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/vector.emf"/>
            </Relationships>
            """;
        var result = DocxToMarkdown.Convert(BuildDocx(emfParagraph, emfRels, ("vector.emf", new byte[] { 1, 2, 3 })));
        Assert.DoesNotContain("{{vex-import-image", result.Markdown, StringComparison.Ordinal);
        Assert.Empty(result.Images);
        Assert.Equal(1, result.SkippedImages);
    }

    [Fact]
    public void Convert_MapsAllHeadingLevels()
    {
        var builder = new StringBuilder();
        for (var level = 1; level <= 6; level++)
        {
            builder.Append("<w:p><w:pPr><w:pStyle w:val=\"Heading").Append(level).Append("\"/></w:pPr><w:r><w:t>层</w:t></w:r></w:p>");
        }
        var result = DocxToMarkdown.Convert(BuildDocx(builder.ToString()));
        Assert.Equal("# 层\n\n## 层\n\n### 层\n\n#### 层\n\n##### 层\n\n###### 层", result.Markdown);
    }

    [Fact]
    public void Convert_CombinesBoldItalicRuns()
    {
        const string combined = """<w:p><w:r><w:rPr><w:b/><w:i/></w:rPr><w:t>混合</w:t></w:r></w:p>""";
        var result = DocxToMarkdown.Convert(BuildDocx(combined));
        Assert.Equal("***混合***", result.Markdown);
    }

    [Fact]
    public void Convert_MergesConsecutiveEmptyParagraphs()
    {
        const string body = """<w:p><w:r><w:t>前段</w:t></w:r></w:p><w:p/><w:p/><w:p/><w:p><w:r><w:t>后段</w:t></w:r></w:p>""";
        var result = DocxToMarkdown.Convert(BuildDocx(body));
        Assert.Equal("前段\n\n后段", result.Markdown);
    }

    [Fact]
    public void Convert_BlankLineSeparatesListFromFollowingParagraph()
    {
        const string body = """
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/></w:numPr></w:pPr><w:r><w:t>项</w:t></w:r></w:p>
            <w:p><w:r><w:t>尾段</w:t></w:r></w:p>
            """;
        var result = DocxToMarkdown.Convert(BuildDocx(body));
        Assert.Equal("- 项\n\n尾段", result.Markdown);
    }

    [Fact]
    public void Convert_RichDocumentGoldenComparison()
    {
        const string body = """
            <w:p><w:pPr><w:pStyle w:val="Heading1"/></w:pPr><w:r><w:t>一级标题</w:t></w:r></w:p>
            <w:p><w:pPr><w:pStyle w:val="Heading3"/></w:pPr><w:r><w:t>三级标题</w:t></w:r></w:p>
            <w:p><w:pPr><w:pStyle w:val="Heading6"/></w:pPr><w:r><w:t>六级标题</w:t></w:r></w:p>
            <w:p><w:r><w:rPr><w:b/><w:i/></w:rPr><w:t>粗斜体</w:t></w:r><w:r><w:t>与</w:t></w:r><w:r><w:rPr><w:b/></w:rPr><w:t>粗体</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/></w:numPr></w:pPr><w:r><w:t>层一</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="1"/></w:numPr></w:pPr><w:r><w:t>层二</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="2"/></w:numPr></w:pPr><w:r><w:t>层三</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/></w:numPr></w:pPr><w:r><w:t>回到层一</w:t></w:r></w:p>
            <w:p><w:hyperlink r:id="rIdLink"><w:r><w:t>示例链接</w:t></w:r></w:hyperlink></w:p>
            <w:p><w:r><w:drawing><a:graphic><a:graphicData><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:blipFill><a:blip r:embed="rIdImg1"/></pic:blipFill></pic:pic></a:graphicData></a:graphic></w:drawing></w:r></w:p>
            <w:p><w:r><w:drawing><a:graphic><a:graphicData><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:blipFill><a:blip r:embed="rIdImg2"/></pic:blipFill></pic:pic></a:graphicData></a:graphic></w:drawing></w:r></w:p>
            <w:p/><w:p/>
            <w:tbl><w:tr><w:tc><w:p><w:r><w:t>列A</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>列B</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>列C</w:t></w:r></w:p></w:tc></w:tr><w:tr><w:tc><w:p><w:r><w:t>值1</w:t></w:r></w:p></w:tc><w:tc><w:p></w:p></w:tc><w:tc><w:p><w:r><w:t>值3</w:t></w:r></w:p></w:tc></w:tr><w:tr><w:tc><w:p><w:r><w:t>值4</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>值5</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>值6</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
            """;
        const string rels = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rIdLink" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.com/doc" TargetMode="External"/>
              <Relationship Id="rIdImg1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/photo1.png"/>
              <Relationship Id="rIdImg2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/photo2.png"/>
            </Relationships>
            """;
        var result = DocxToMarkdown.Convert(BuildDocx(body, rels, ("photo1.png", TinyPng), ("photo2.png", TinyPng)));
        Assert.Equal(
            "# 一级标题\n\n" +
            "### 三级标题\n\n" +
            "###### 六级标题\n\n" +
            "***粗斜体***与**粗体**\n\n" +
            "- 层一\n  - 层二\n    - 层三\n- 回到层一\n\n" +
            "[示例链接](https://example.com/doc)\n\n" +
            "{{vex-import-image:0}}\n\n" +
            "{{vex-import-image:1}}\n\n" +
            "| 列A | 列B | 列C |\n| --- | --- | --- |\n| 值1 |  | 值3 |\n| 值4 | 值5 | 值6 |",
            result.Markdown);
        Assert.Equal(2, result.Images.Count);
        Assert.Equal("photo1.png", result.Images[0].FileName);
        Assert.Equal("photo2.png", result.Images[1].FileName);
    }

    [Fact]
    public void MergeImages_MissingClosingBraceKeepsTextUntouched()
    {
        var merged = ImportService.MergeImages("前 {{vex-import-image:0 无闭合", new Dictionary<int, string> { [0] = "assets/a.png" });
        Assert.Equal("前 {{vex-import-image:0 无闭合", merged);
    }
}

[Collection("VexSequential")]
public sealed class ImportServiceTests
{
    private readonly string _root;

    public ImportServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-import-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public void Analyze_HtmlFileReturnsConvertedMarkdown()
    {
        var source = Path.Combine(_root, "page.html");
        File.WriteAllText(source, "<html><body><h1>标题</h1><p>正文</p></body></html>");
        var preview = ImportService.Analyze(source);
        Assert.Equal("html", preview.Kind);
        Assert.Contains("标题", preview.Markdown, StringComparison.Ordinal);
        Assert.Empty(preview.Images);
    }

    [Fact]
    public void Analyze_DocxReturnsImagesAndMarkdown()
    {
        var source = Path.Combine(_root, "doc.docx");
        File.WriteAllBytes(source, BuildDocxForImport());
        var preview = ImportService.Analyze(source);
        Assert.Equal("docx", preview.Kind);
        Assert.Equal("doc.docx", Path.GetFileName(preview.SourcePath));
        Assert.Single(preview.Images);
    }

    [Fact]
    public void Analyze_UnsupportedExtensionThrows()
    {
        var source = Path.Combine(_root, "doc.pdf");
        File.WriteAllText(source, "not really pdf");
        Assert.Throws<NotSupportedException>(() => ImportService.Analyze(source));
    }

    [Fact]
    public void MergeImages_ReplacesPlaceholdersWithRelativePaths()
    {
        var merged = ImportService.MergeImages(
            "前 {{vex-import-image:0}} 中 {{vex-import-image:1}} 后 {{vex-import-image:9}}",
            new Dictionary<int, string> { [0] = "assets/a.png", [1] = "assets/b.jpg" });
        Assert.Equal("前 ![](assets/a.png) 中 ![](assets/b.jpg) 后 ", merged);
    }

    [Fact]
    public void Analyze_GbkHtmlWithoutBomDecodesCorrectly()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var source = Path.Combine(_root, "gbk.html");
        File.WriteAllBytes(source, System.Text.Encoding.GetEncoding("GB18030").GetBytes(
            "<html><head><meta charset=\"gbk\"></head><body><p>中文正文测试</p></body></html>"));
        var preview = ImportService.Analyze(source);
        Assert.Contains("中文正文测试", preview.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Analyze_Utf8HtmlWithoutBomUnchanged()
    {
        var source = Path.Combine(_root, "utf8.html");
        File.WriteAllBytes(source, new System.Text.UTF8Encoding(false).GetBytes(
            "<html><body><p>无 BOM 的 UTF-8 正文</p></body></html>"));
        var preview = ImportService.Analyze(source);
        Assert.Contains("无 BOM 的 UTF-8 正文", preview.Markdown, StringComparison.Ordinal);
    }

    private static byte[] BuildDocxForImport()
    {
        const string imageParagraph = """<w:p><w:r><w:drawing><a:graphic><a:graphicData><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:blipFill><a:blip r:embed="rIdImage1"/></pic:blipFill></pic:pic></a:graphicData></a:graphic></w:drawing></w:r></w:p>""";
        const string rels = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rIdImage1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/picture.png"/>
            </Relationships>
            """;
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            var document = archive.CreateEntry("word/document.xml");
            using (var stream = document.Open())
            {
                var xml = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" +
                    "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"" +
                    " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"" +
                    " xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\">\n<w:body>" +
                    "<w:p><w:r><w:t>正文</w:t></w:r></w:p>" + imageParagraph + "</w:body></w:document>";
                stream.Write(Encoding.UTF8.GetBytes(xml));
            }
            var relsEntry = archive.CreateEntry("word/_rels/document.xml.rels");
            using (var stream = relsEntry.Open())
            {
                stream.Write(Encoding.UTF8.GetBytes(rels));
            }
            var image = archive.CreateEntry("word/media/picture.png");
            using (var stream = image.Open())
            {
                stream.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            }
        }
        return memory.ToArray();
    }
}
