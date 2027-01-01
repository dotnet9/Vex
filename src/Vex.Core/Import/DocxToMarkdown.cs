using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Vex.Core.Import;

public sealed record DocxImportImage(int Index, string FileName, byte[] Bytes);

public sealed record DocxImportResult(string Markdown, IReadOnlyList<DocxImportImage> Images, int SkippedImages);

public static class DocxToMarkdown
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace M = "http://schemas.openxmlformats.org/officeDocument/2006/math";

    private const string ImagePlaceholderPrefix = "{{vex-import-image:";

    public static DocxImportResult Convert(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using var stream = new MemoryStream(bytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var documentXml = ReadEntry(archive, "word/document.xml");
        var relationships = ReadRelationships(archive);
        var document = XDocument.Parse(documentXml);
        var body = document.Root?.Element(W + "body") ?? throw new InvalidDataException("word/document.xml missing body");
        var images = new List<DocxImportImage>();
        var imageIndexByRelationship = new Dictionary<string, int>(StringComparer.Ordinal);
        var builder = new StringBuilder();
        var skippedImages = 0;
        foreach (var element in body.Elements())
        {
            if (element.Name == W + "sectPr") continue;
            if (element.Name == W + "tbl")
            {
                AppendTable(builder, archive, element, relationships, imageIndexByRelationship, images, ref skippedImages);
                continue;
            }
            if (element.Name == W + "p")
            {
                AppendParagraph(builder, archive, element, relationships, imageIndexByRelationship, images, ref skippedImages, listLevel: -1);
                continue;
            }
            if (element.Name == W + "sdt")
            {
                var content = element.Element(W + "sdtContent");
                if (content is null) continue;
                foreach (var inner in content.Elements())
                {
                    if (inner.Name == W + "tbl") AppendTable(builder, archive, inner, relationships, imageIndexByRelationship, images, ref skippedImages);
                    else if (inner.Name == W + "p") AppendParagraph(builder, archive, inner, relationships, imageIndexByRelationship, images, ref skippedImages, listLevel: -1);
                }
            }
        }
        return new DocxImportResult(NormalizeBlankLines(builder.ToString()), images, skippedImages);
    }

    private static string ReadEntry(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry(path) ?? throw new InvalidDataException("docx missing " + path);
        using var stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] ReadEntryBytes(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry("word/" + path) ?? throw new InvalidDataException("docx missing " + path);
        using var stream = entry.Open();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static Dictionary<string, (string Target, bool External)> ReadRelationships(ZipArchive archive)
    {
        var result = new Dictionary<string, (string, bool)>(StringComparer.Ordinal);
        var entry = archive.GetEntry("word/_rels/document.xml.rels");
        if (entry is null) return result;
        using var stream = entry.Open();
        var rels = XDocument.Load(stream);
        foreach (var rel in rels.Root!.Elements())
        {
            var id = (string?)rel.Attribute("Id");
            var target = (string?)rel.Attribute("Target");
            if (id is null || target is null) continue;
            var external = string.Equals((string?)rel.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase);
            result[id] = (target, external);
        }
        return result;
    }

    private static void AppendParagraph(StringBuilder builder, ZipArchive archive, XElement paragraph,
        Dictionary<string, (string Target, bool External)> relationships,
        Dictionary<string, int> imageIndexByRelationship, List<DocxImportImage> images, ref int skippedImages, int listLevel)
    {
        var inline = new StringBuilder();
        var properties = paragraph.Element(W + "pPr");
        var style = properties?.Element(W + "pStyle")?.Attribute(W + "val")?.Value ?? string.Empty;
        var nestedList = properties?.Element(W + "numPr");
        var level = listLevel;
        if (nestedList is not null && listLevel < 0)
        {
            var ilvl = nestedList.Element(W + "ilvl")?.Attribute(W + "val")?.Value ?? "0";
            level = int.TryParse(ilvl, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed is >= 0 and < 8 ? parsed : 0;
        }
        var text = CollectRuns(archive, paragraph, relationships, imageIndexByRelationship, images, ref skippedImages).Trim();
        if (text.Length == 0)
        {
            return;
        }
        var heading = HeadingLevel(style);
        if (heading > 0)
        {
            EnsureBlankLine(builder);
            builder.Append('#', heading).Append(' ').Append(text).Append("\n\n");
            return;
        }
        if (level >= 0)
        {
            builder.Append(' ', level * 2).Append("- ").Append(text).Append('\n');
            return;
        }
        EnsureBlankLine(builder);
        builder.Append(text).Append("\n\n");
    }

    private static void EnsureBlankLine(StringBuilder builder)
    {
        if (builder.Length == 0) return;
        if (builder[^1] != '\n') builder.Append('\n');
        if (builder.Length < 2 || builder[^2] != '\n') builder.Append('\n');
    }

    private static string CollectRuns(ZipArchive archive, XElement container,
        Dictionary<string, (string Target, bool External)> relationships,
        Dictionary<string, int> imageIndexByRelationship, List<DocxImportImage> images, ref int skippedImages)
    {
        var inline = new StringBuilder();
        CollectRunsInto(archive, container, inline, relationships, imageIndexByRelationship, images, ref skippedImages);
        return inline.ToString();
    }

    private static void CollectRunsInto(ZipArchive archive, XElement container, StringBuilder inline,
        Dictionary<string, (string Target, bool External)> relationships,
        Dictionary<string, int> imageIndexByRelationship, List<DocxImportImage> images, ref int skippedImages)
    {
        foreach (var run in container.Elements())
        {
            if (run.Name == W + "r")
            {
                var bold = run.Element(W + "rPr")?.Element(W + "b") is not null;
                var italic = run.Element(W + "rPr")?.Element(W + "i") is not null;
                var segment = new StringBuilder();
                foreach (var part in run.Elements())
                {
                    if (part.Name == W + "t")
                    {
                        segment.Append(part.Value);
                    }
                    else if (part.Name == W + "tab")
                    {
                        segment.Append(' ');
                    }
                    else if (part.Name == W + "br")
                    {
                        segment.Append('\n');
                    }
                    else if (part.Name == W + "drawing")
                    {
                        AppendDrawing(archive, part, relationships, imageIndexByRelationship, images, ref skippedImages, segment);
                    }
                }
                AppendStyled(inline, segment.ToString(), bold, italic);
            }
            else if (run.Name == W + "hyperlink")
            {
                var id = (string?)run.Attribute(R + "id");
                var label = CollectRuns(archive, run, relationships, imageIndexByRelationship, images, ref skippedImages);
                if (id is not null && relationships.TryGetValue(id, out var link) && link.External)
                {
                    inline.Append('[').Append(label).Append("](").Append(link.Target).Append(')');
                }
                else
                {
                    inline.Append(label);
                }
            }
            else if (run.Name == W + "smartTag" || run.Name == W + "ins" || run.Name == W + "sdt")
            {
                CollectRunsInto(archive, run, inline, relationships, imageIndexByRelationship, images, ref skippedImages);
            }
        }
    }

    private static void AppendDrawing(ZipArchive archive, XElement drawing,
        Dictionary<string, (string Target, bool External)> relationships,
        Dictionary<string, int> imageIndexByRelationship, List<DocxImportImage> images, ref int skippedImages,
        StringBuilder inline)
    {
        var blip = drawing.Descendants(A + "blip").FirstOrDefault();
        var id = blip?.Attribute(R + "embed")?.Value ?? blip?.Attribute(R + "link")?.Value;
        if (id is null || !relationships.TryGetValue(id, out var link) || link.External)
        {
            skippedImages++;
            return;
        }
        if (imageIndexByRelationship.TryGetValue(id, out var existing))
        {
            inline.Append(ImagePlaceholderPrefix).Append(existing).Append("}}");
            return;
        }
        var entryPath = link.Target.Replace('\\', '/');
        if (entryPath.StartsWith("word/", StringComparison.OrdinalIgnoreCase))
        {
            entryPath = entryPath["word/".Length..];
        }
        if (!entryPath.Contains('/', StringComparison.Ordinal))
        {
            entryPath = "media/" + entryPath;
        }
        var extension = Path.GetExtension(entryPath).ToLowerInvariant();
        if (extension is not ".png" and not ".jpg" and not ".jpeg" and not ".gif" and not ".bmp" and not ".webp")
        {
            skippedImages++;
            return;
        }
        try
        {
            var bytes = ReadEntryBytes(archive, entryPath);
            var index = images.Count;
            images.Add(new DocxImportImage(index, Path.GetFileName(entryPath), bytes));
            imageIndexByRelationship[id] = index;
            inline.Append(ImagePlaceholderPrefix).Append(index).Append("}}");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocxImport] {entryPath}: {error.Message}", error);
            skippedImages++;
        }
    }

    private static void AppendStyled(StringBuilder inline, string segment, bool bold, bool italic)
    {
        if (segment.Length == 0) return;
        if (bold && italic)
        {
            inline.Append("***").Append(segment).Append("***");
        }
        else if (bold)
        {
            inline.Append("**").Append(segment).Append("**");
        }
        else if (italic)
        {
            inline.Append('*').Append(segment).Append('*');
        }
        else
        {
            inline.Append(segment);
        }
    }

    private static void AppendTable(StringBuilder builder, ZipArchive archive, XElement table,
        Dictionary<string, (string Target, bool External)> relationships,
        Dictionary<string, int> imageIndexByRelationship, List<DocxImportImage> images, ref int skippedImages)
    {
        var rows = table.Elements(W + "tr").ToList();
        if (rows.Count == 0) return;
        EnsureBlankLine(builder);
        for (var index = 0; index < rows.Count; index++)
        {
            var cells = new List<string>();
            foreach (var cell in rows[index].Elements(W + "tc"))
            {
                var cellText = new StringBuilder();
                foreach (var paragraph in cell.Descendants(W + "p"))
                {
                    var inline = CollectRuns(archive, paragraph, relationships, imageIndexByRelationship, images, ref skippedImages).Trim();
                    if (cellText.Length > 0 && inline.Length > 0) cellText.Append(' ');
                    cellText.Append(inline);
                }
                var value = cellText.ToString().Trim().Replace("|", "\\|").Replace("\n", " ");
                cells.Add(value);
            }
            builder.Append("| ").Append(string.Join(" | ", cells)).Append(" |\n");
            if (index == 0)
            {
                builder.Append('|');
                for (var column = 0; column < cells.Count; column++) builder.Append(" --- |");
                builder.Append('\n');
            }
        }
        builder.Append('\n');
    }

    private static int HeadingLevel(string style)
    {
        if (style.Length == 0) return 0;
        var compact = style.Replace(" ", string.Empty, StringComparison.Ordinal);
        if (string.Equals(compact, "Title", StringComparison.OrdinalIgnoreCase)) return 1;
        for (var level = 1; level <= 6; level++)
        {
            var en = "Heading" + level.ToString(CultureInfo.InvariantCulture);
            var zh = "标题" + level.ToString(CultureInfo.InvariantCulture);
            if (string.Equals(compact, en, StringComparison.OrdinalIgnoreCase) || compact.Contains(en, StringComparison.OrdinalIgnoreCase)) return level;
            if (compact.Contains(zh, StringComparison.Ordinal)) return level;
        }
        return 0;
    }

    private static string NormalizeBlankLines(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var result = new List<string>(lines.Length);
        var blanks = 0;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                blanks++;
                if (blanks > 1) continue;
                result.Add(line);
            }
            else
            {
                blanks = 0;
                result.Add(line);
            }
        }
        while (result.Count > 0 && result[^1].Length == 0) result.RemoveAt(result.Count - 1);
        while (result.Count > 0 && result[0].Length == 0) result.RemoveAt(0);
        return string.Join("\n", result);
    }
}
