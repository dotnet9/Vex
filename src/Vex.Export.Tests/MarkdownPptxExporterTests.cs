using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Vex.Export;
using Xunit;

namespace Lang.WorkbenchView.ExportTests;

public sealed class MarkdownPptxExporterTests : IDisposable
{
    private readonly string _root;

    public MarkdownPptxExporterTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-pptx-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Export_ImageMode_WritesCompletePackage()
    {
        var output = Path.Combine(_root, "slides-image.pptx");

        MarkdownPptxExporter.Export(new MarkdownExportDocument(SampleDocument()), output, mode: PptxExportMode.Image);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        AssertRequiredParts(archive, slideCount: 2, minMedia: 2);
        foreach (var name in RequiredXmlParts(2))
        {
            ParseXml(archive, name);
        }
        AssertPresentationRIdsResolve(archive, ReadPart(archive, "ppt/presentation.xml"));
        var slide1 = ReadPart(archive, "ppt/slides/slide1.xml");
        Assert.Contains("<p:pic>", slide1);
        Assert.Contains("r:embed=\"rId2\"", slide1);
    }

    [Fact]
    public void Export_TextMode_KeepsEditableTextAndEmbedsTablePicture()
    {
        var output = Path.Combine(_root, "slides-text.pptx");

        MarkdownPptxExporter.Export(new MarkdownExportDocument(SampleDocument()), output, mode: PptxExportMode.Text);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        AssertRequiredParts(archive, slideCount: 2, minMedia: 1);
        foreach (var name in RequiredXmlParts(2))
        {
            ParseXml(archive, name);
        }
        AssertPresentationRIdsResolve(archive, ReadPart(archive, "ppt/presentation.xml"));
        var slide1 = ReadPart(archive, "ppt/slides/slide1.xml");
        Assert.Contains("<p:sp>", slide1);
        Assert.Contains("<p:pic>", slide1);
        Assert.Contains("normAutofit", slide1);
        Assert.Contains("第一步", slide1);
        var slide2 = ReadPart(archive, "ppt/slides/slide2.xml");
        Assert.Contains("项目甲", slide2);
        Assert.Contains("buChar", slide2);
        Assert.Contains("normAutofit", slide2);
    }

    [Fact]
    public void Export_TextMode_CodeLinesUseMonospaceHighlight()
    {
        var output = Path.Combine(_root, "slides-code.pptx");
        const string document = "# 代码页\n\n```csharp\nvar x = 1;\n```\n";

        MarkdownPptxExporter.Export(new MarkdownExportDocument(document), output, mode: PptxExportMode.Text);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        var slide1 = ReadPart(archive, "ppt/slides/slide1.xml");
        ParseXml(archive, "ppt/slides/slide1.xml");
        Assert.Contains("var x = 1;", slide1);
        Assert.Contains("highlight", slide1);
    }

    [Fact]
    public void Export_ContentTypesCoverEverySlide()
    {
        var output = Path.Combine(_root, "slides-count.pptx");
        const string document = "# 甲\n\n内容。\n\n---\n\n# 乙\n\n内容。\n\n---\n\n# 丙\n\n内容。\n";

        MarkdownPptxExporter.Export(new MarkdownExportDocument(document), output);

        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        AssertRequiredParts(archive, slideCount: 3, minMedia: 3);
        var contentTypes = ReadPart(archive, "[Content_Types].xml");
        Assert.Contains("/ppt/slides/slide3.xml", contentTypes);
        var presentation = ReadPart(archive, "ppt/presentation.xml");
        Assert.Contains("rId10", presentation);
        Assert.Contains("rId12", presentation);
        AssertPresentationRIdsResolve(archive, presentation);
    }

    private static void AssertPresentationRIdsResolve(ZipArchive archive, string presentationXml)
    {
        var rels = ReadPart(archive, "ppt/_rels/presentation.xml.rels");
        var matches = System.Text.RegularExpressions.Regex.Matches(presentationXml, "r:id=\"(rId\\d+)\"");
        Assert.True(matches.Count > 0, "presentation has no relationship references");
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            Assert.Contains($"Id=\"{match.Groups[1].Value}\"", rels);
        }
    }

    private static string SampleDocument()
    {
        return "# 第一步 标题\n\n正文 **加粗** 与 `行内代码`。\n\n| 列A | 列B |\n| --- | --- |\n| 1 | 2 |\n\n---\n\n## 第二步\n\n- 项目甲\n- 项目乙\n";
    }

    private static IEnumerable<string> RequiredXmlParts(int slideCount)
    {
        yield return "[Content_Types].xml";
        yield return "_rels/.rels";
        yield return "ppt/presentation.xml";
        yield return "ppt/_rels/presentation.xml.rels";
        yield return "ppt/theme/theme1.xml";
        yield return "ppt/slideMasters/slideMaster1.xml";
        yield return "ppt/slideMasters/_rels/slideMaster1.xml.rels";
        yield return "ppt/slideLayouts/slideLayout1.xml";
        yield return "ppt/slideLayouts/_rels/slideLayout1.xml.rels";
        for (var i = 1; i <= slideCount; i++)
        {
            yield return $"ppt/slides/slide{i}.xml";
            yield return $"ppt/slides/_rels/slide{i}.xml.rels";
        }
    }

    private static void AssertRequiredParts(ZipArchive archive, int slideCount, int minMedia)
    {
        foreach (var name in RequiredXmlParts(slideCount))
        {
            Assert.True(archive.GetEntry(name) is not null, $"missing part {name}");
        }
        var mediaCount = archive.Entries.Count(entry => entry.FullName.StartsWith("ppt/media/", StringComparison.Ordinal));
        Assert.True(mediaCount >= minMedia, $"media {mediaCount} < {minMedia}");
    }

    private static void ParseXml(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        var document = XDocument.Load(stream);
        Assert.NotNull(document.Root);
    }

    private static string ReadPart(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
