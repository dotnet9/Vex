using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Core.FrontMatter;

namespace Vex.Core.Export;

public sealed record EpubChapter(string Title, int Level);

public sealed record EpubImage(string SourcePath, string EntryPath, byte[] Bytes);

public static class EpubExporter
{
    public const string MimeType = "application/epub+zip";

    private static readonly Regex ImagePattern = new(@"!\[([^\]]*)\]\(([^)\s]+)\)", RegexOptions.Compiled);

    public static Task ExportAsync(string markdown, string outputPath, string? title = null,
        Func<string, byte[]?>? imageResolver = null, string? language = null) =>
        Task.Run(() => Export(markdown, outputPath, title, imageResolver, language));

    public static void Export(string markdown, string outputPath, string? title = null,
        Func<string, byte[]?>? imageResolver = null, string? language = null)
    {
        var destination = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(destination) ?? ".";
        Directory.CreateDirectory(directory);
        var frontMatter = FrontMatterService.Parse(markdown);
        var bookTitle = title
            ?? frontMatter.Entries.FirstOrDefault(entry => entry.Key.Equals("title", StringComparison.OrdinalIgnoreCase))?.Value
            ?? "Document";
        var languageTag = language
            ?? frontMatter.Entries.FirstOrDefault(entry => entry.Key.Equals("language", StringComparison.OrdinalIgnoreCase))?.Value
            ?? CultureInfo.CurrentUICulture.Name;
        var images = CollectImages(markdown, imageResolver);
        var rewritten = RewriteImages(markdown, images);
        var body = ExportService.RenderBodyHtml(rewritten);
        var chapters = ExtractChapters(rewritten);
        var uuid = ComputeUuid(markdown, bookTitle);
        var modified = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var xhtml = BuildChapterXhtml(bookTitle, body);
        var nav = BuildNavXhtml(chapters);
        var opf = BuildPackage(bookTitle, uuid, modified, languageTag, images);
        var ncx = BuildTocNcx(bookTitle, uuid, chapters);
        var css = ExportService.DefaultCss;

        using var archive = ZipFile.Open(destination, ZipArchiveMode.Create);
        var mimeTypeEntry = archive.CreateEntry("mimetype", CompressionLevel.NoCompression);
        using (var writer = new StreamWriter(mimeTypeEntry.Open(), new UTF8Encoding(false)))
        {
            writer.Write(MimeType);
        }
        WriteEntry(archive, "META-INF/container.xml", BuildContainer());
        WriteEntry(archive, "OEBPS/content.opf", opf);
        WriteEntry(archive, "OEBPS/document.xhtml", xhtml);
        WriteEntry(archive, "OEBPS/nav.xhtml", nav);
        WriteEntry(archive, "OEBPS/toc.ncx", ncx);
        WriteEntry(archive, "OEBPS/style.css", css);
        foreach (var image in images)
        {
            var entry = archive.CreateEntry("OEBPS/" + image.EntryPath, CompressionLevel.Optimal);
            using var stream = entry.Open();
            stream.Write(image.Bytes, 0, image.Bytes.Length);
        }
    }

    public static string BuildContainer() => """
        <?xml version="1.0" encoding="UTF-8"?>
        <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
          <rootfiles>
            <rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>
          </rootfiles>
        </container>
        """;

    public static IReadOnlyList<EpubImage> CollectImages(string markdown, Func<string, byte[]?>? imageResolver)
    {
        if (imageResolver is null) return [];
        var images = new List<EpubImage>();
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in ImagePattern.Matches(markdown))
        {
            var source = match.Groups[2].Value;
            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || source.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            if (seen.ContainsKey(source)) continue;
            var bytes = imageResolver(source);
            if (bytes is null || bytes.Length == 0) continue;
            var extension = Path.GetExtension(source) is { Length: > 0 } existing ? existing.ToLowerInvariant() : ".png";
            var entryPath = "images/img" + (seen.Count + 1) + extension;
            seen[source] = entryPath;
            images.Add(new EpubImage(source, entryPath, bytes));
        }
        return images;
    }

    public static string RewriteImages(string markdown, IReadOnlyList<EpubImage> images)
    {
        if (images.Count == 0) return markdown;
        return ImagePattern.Replace(markdown, match =>
        {
            var source = match.Groups[2].Value;
            var image = images.FirstOrDefault(item => string.Equals(item.SourcePath, source, StringComparison.OrdinalIgnoreCase));
            return image is null ? match.Value : "![" + match.Groups[1].Value + "](" + image.EntryPath + ")";
        });
    }

    public static IReadOnlyList<EpubChapter> ExtractChapters(string markdown)
    {
        var body = FrontMatterService.Parse(markdown).Body.Replace("\r\n", "\n");
        var blocks = MarkdownParser.Parse(body);
        return blocks.OfType<HeadingBlock>()
            .Where(heading => heading.Level is >= 1 and <= 3)
            .Select(heading => new EpubChapter(InlineText(heading.Content), heading.Level))
            .Where(chapter => chapter.Title.Length > 0)
            .ToList();
    }

    public static string BuildChapterXhtml(string title, string body)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        builder.Append("<!DOCTYPE html>\n");
        builder.Append("<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\" lang=\"zxx\" xml:lang=\"zxx\">\n");
        builder.Append("<head>\n<title>").Append(Escape(title)).Append("</title>\n");
        builder.Append("<link rel=\"stylesheet\" type=\"text/css\" href=\"style.css\"/>\n</head>\n<body>\n");
        builder.Append(FixVoidElements(body));
        builder.Append("\n</body>\n</html>\n");
        return builder.ToString();
    }

    public static string BuildNavXhtml(IReadOnlyList<EpubChapter> chapters)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        builder.Append("<!DOCTYPE html>\n");
        builder.Append("<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\" lang=\"zxx\" xml:lang=\"zxx\">\n");
        builder.Append("<head><title>Table of Contents</title></head>\n<body>\n");
        builder.Append("<nav epub:type=\"toc\" id=\"toc\">\n<h1>Table of Contents</h1>\n");
        if (chapters.Count == 0)
        {
            builder.Append("<ol><li><a href=\"document.xhtml\">Document</a></li></ol>\n");
        }
        else
        {
            builder.Append("<ol>\n");
            foreach (var chapter in chapters)
            {
                builder.Append("<li><a href=\"document.xhtml\">").Append(Escape(chapter.Title)).Append("</a></li>\n");
            }
            builder.Append("</ol>\n");
        }
        builder.Append("</nav>\n</body>\n</html>\n");
        return builder.ToString();
    }

    public static string BuildTocNcx(string title, string uuid, IReadOnlyList<EpubChapter> chapters)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        builder.Append("<ncx xmlns=\"http://www.daisy.org/z3986/2005/ncx/\" version=\"2005-1\">\n");
        builder.Append("<head>\n<meta name=\"dtb:uid\" content=\"urn:uuid:").Append(Escape(uuid)).Append("\"/>\n</head>\n");
        builder.Append("<docTitle><text>").Append(Escape(title)).Append("</text></docTitle>\n");
        builder.Append("<navMap>\n");
        builder.Append("<navPoint id=\"navpoint-1\" playOrder=\"1\"><navLabel><text>").Append(Escape(title))
            .Append("</text></navLabel><content src=\"document.xhtml\"/></navPoint>\n");
        for (var index = 0; index < chapters.Count; index++)
        {
            builder.Append("<navPoint id=\"navpoint-").Append(index + 2).Append("\" playOrder=\"").Append(index + 2)
                .Append("\"><navLabel><text>").Append(Escape(chapters[index].Title))
                .Append("</text></navLabel><content src=\"document.xhtml\"/></navPoint>\n");
        }
        builder.Append("</navMap>\n</ncx>\n");
        return builder.ToString();
    }

    public static string BuildPackage(string title, string uuid, string modified, string language, IReadOnlyList<EpubImage> images)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        builder.Append("<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"book-id\" xml:lang=\"").Append(Escape(language)).Append("\">\n");
        builder.Append("<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\">\n");
        builder.Append("<dc:identifier id=\"book-id\">urn:uuid:").Append(Escape(uuid)).Append("</dc:identifier>\n");
        builder.Append("<dc:title>").Append(Escape(title)).Append("</dc:title>\n");
        builder.Append("<dc:language>").Append(Escape(language)).Append("</dc:language>\n");
        builder.Append("<meta property=\"dcterms:modified\">").Append(Escape(modified)).Append("</meta>\n");
        builder.Append("</metadata>\n");
        builder.Append("<manifest>\n");
        builder.Append("<item id=\"document\" href=\"document.xhtml\" media-type=\"application/xhtml+xml\"/>\n");
        builder.Append("<item id=\"nav\" href=\"nav.xhtml\" media-type=\"application/xhtml+xml\" properties=\"nav\"/>\n");
        builder.Append("<item id=\"ncx\" href=\"toc.ncx\" media-type=\"application/x-dtbncx+xml\"/>\n");
        builder.Append("<item id=\"css\" href=\"style.css\" media-type=\"text/css\"/>\n");
        foreach (var image in images)
        {
            builder.Append("<item id=\"").Append(Escape(Path.GetFileNameWithoutExtension(image.EntryPath)))
                .Append("\" href=\"").Append(Escape(image.EntryPath)).Append("\" media-type=\"")
                .Append(ImageMediaType(image.EntryPath)).Append("\"/>\n");
        }
        builder.Append("</manifest>\n");
        builder.Append("<spine toc=\"ncx\">\n<itemref idref=\"document\"/>\n</spine>\n");
        builder.Append("</package>\n");
        return builder.ToString();
    }

    public static string FixVoidElements(string body) =>
        VoidElement.Replace(body, match => "<" + match.Groups[1].Value + match.Groups[2].Value + " />");

    private static readonly Regex VoidElement = new("<(input|img|br|hr)((?:[^>/]|/(?!>))*)>", RegexOptions.Compiled);

    private static string ImageMediaType(string entryPath) =>
        Path.GetExtension(entryPath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".webp" => "image/webp",
            _ => "image/png",
        };

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string InlineText(InlineContent content)
    {
        var text = content.Text;
        return text.Length == 0 ? string.Empty : Regex.Replace(text, "\\s+", " ").Trim();
    }

    private static string ComputeUuid(string markdown, string title)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(title + "\n" + markdown));
        return new Guid(hash).ToString("D");
    }

    private static string Escape(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
