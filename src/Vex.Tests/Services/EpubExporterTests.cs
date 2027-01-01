using System.IO.Compression;
using System.Text;
using Vex.Core.Export;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class EpubExporterTests : IDisposable
{
    private readonly string _root;

    public EpubExporterTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-epub-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private string Export(string markdown, Func<string, byte[]?>? images = null, string? title = null, string? language = null)
    {
        var path = Path.Combine(_root, Path.GetRandomFileName() + ".epub");
        EpubExporter.Export(markdown, path, title, images, language);
        return path;
    }

    private static ZipArchiveEntry Entry(ZipArchive archive, string name) =>
        archive.GetEntry(name) ?? throw new InvalidOperationException("missing entry " + name);

    private static string Text(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(Entry(archive, name).Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    [Fact]
    public void MimeType_IsFirstEntryStoredUncompressedWithExactContent()
    {
        var path = Export("# 标题");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var entries = archive.Entries;
        Assert.Equal("mimetype", entries[0].FullName);
        Assert.Equal(CompressionLevel.NoCompression, GetCompression(entries[0]));
        using var reader = new StreamReader(entries[0].Open(), Encoding.ASCII);
        Assert.Equal(EpubExporter.MimeType, reader.ReadToEnd());
    }

    private static CompressionLevel GetCompression(ZipArchiveEntry entry) =>
        entry.CompressedLength == entry.Length ? CompressionLevel.NoCompression : CompressionLevel.Optimal;

    [Fact]
    public void Container_PointsAtPackage()
    {
        var path = Export("正文");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        Assert.Contains("OEBPS/content.opf", Text(archive, "META-INF/container.xml"));
    }

    [Fact]
    public void Package_CarriesMetadataManifestAndSpine()
    {
        var path = Export("# 一章\n\n正文", title: "书名", language: "zh-CN");        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var opf = Text(archive, "OEBPS/content.opf");
        Assert.Contains("<dc:title>书名</dc:title>", opf);
        Assert.Contains("<dc:language>zh-CN</dc:language>", opf);
        Assert.Contains("urn:uuid:", opf);
        Assert.Contains("dcterms:modified", opf);
        Assert.Contains("href=\"nav.xhtml\" media-type=\"application/xhtml+xml\" properties=\"nav\"", opf);
        Assert.Contains("<itemref idref=\"document\"/>", opf);
    }

    [Fact]
    public void NavListsHeadingsAndNcxExists()
    {
        var path = Export("# 一级\n\n段落\n\n## 二级\n\n### 三级\n\n#### 四级");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var nav = Text(archive, "OEBPS/nav.xhtml");
        Assert.Contains("epub:type=\"toc\"", nav);
        Assert.Contains("一级", nav);
        Assert.Contains("二级", nav);
        Assert.Contains("三级", nav);
        Assert.DoesNotContain("四级", nav);
        Assert.NotEmpty(Text(archive, "OEBPS/toc.ncx"));
    }

    [Fact]
    public void ChapterXhtmlEscapesAndFixesVoidElements()
    {
        var markdown = "带<标记>与 & 符号\n\n- [ ] 待办\n\n![图](img.png)";
        var path = Export(markdown, images: _ => [1, 2, 3]);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var xhtml = Text(archive, "OEBPS/document.xhtml");
        Assert.Contains("&lt;标记&gt;", xhtml);
        Assert.Contains("&amp;", xhtml);
        Assert.DoesNotContain("<img src=\"images/img1.png\" alt=\"图\">", xhtml);
        Assert.Contains("<img src=\"images/img1.png\" alt=\"图\" />", xhtml);
        Assert.DoesNotContain("<input type=\"checkbox\" disabled>", xhtml);
    }

    [Fact]
    public void LocalImagesAreEmbeddedAndReferenced()
    {
        var bytes = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        var path = Export("![封面](cover.png)", images: _ => bytes);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var entry = Entry(archive, "OEBPS/images/img1.png");
        using var reader = new BinaryReader(entry.Open());
        Assert.Equal(bytes, reader.ReadBytes((int)entry.Length));
        var xhtml = Text(archive, "OEBPS/document.xhtml");
        Assert.Contains("src=\"images/img1.png\"", xhtml);
        var opf = Text(archive, "OEBPS/content.opf");
        Assert.Contains("href=\"images/img1.png\" media-type=\"image/png\"", opf);
    }

    [Fact]
    public void RemoteImagesAreNotEmbedded()
    {
        var path = Export("![远程](https://example.com/pic.png)", images: _ => null);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        Assert.Empty(archive.Entries.Where(entry => entry.FullName.StartsWith("OEBPS/images/", StringComparison.Ordinal)));
        var opf = Text(archive, "OEBPS/content.opf");
        Assert.DoesNotContain("pic.png", opf);
    }

    [Fact]
    public void RepeatedImageReusesSingleEntry()
    {
        var path = Export("![一](a.png)\n\n![二](a.png)", images: _ => [9, 9]);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        var imageEntries = archive.Entries.Where(entry => entry.FullName.StartsWith("OEBPS/images/", StringComparison.Ordinal)).ToList();
        var entryCount = Assert.Single(imageEntries);
        Assert.Equal("OEBPS/images/img1.png", entryCount.FullName);
    }

    [Fact]
    public void ExtractChaptersTrimsWhitespaceAndFiltersDeepHeadings()
    {
        var chapters = EpubExporter.ExtractChapters("#  主  标题  \n\n正文\n\n#### 深层");
        Assert.Single(chapters);
        Assert.Equal("主 标题", chapters[0].Title);
        Assert.Equal(1, chapters[0].Level);
    }

    [Fact]
    public void FrontMatterTitleWinsWhenTitleOmitted()
    {
        var path = Export("---\ntitle: 前置书名\n---\n\n正文");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Read);
        Assert.Contains("<dc:title>前置书名</dc:title>", Text(archive, "OEBPS/content.opf"));
    }

    [Fact]
    public void ExportServiceDispatchesEpubFormat()
    {
        var output = Path.Combine(_root, "dispatch.epub");
        Vex.Core.Export.ExportService.ExportAsync(new Vex.Export.MarkdownExportDocument("# 分发"), "epub", output)
            .GetAwaiter().GetResult();
        using var archive = ZipFile.Open(output, ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("mimetype"));
    }
}
