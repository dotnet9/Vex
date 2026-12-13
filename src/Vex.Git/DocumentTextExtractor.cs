using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vex.Git;

public static class DocumentTextExtractor
{
        public static bool IsConvertiblePath(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext is ".docx" or ".xlsx" or ".pptx" or ".pdf";
    }

        public static string? TryExtract(Stream content, string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        try
        {
            
            if (!content.CanSeek)
            {
                var buffered = new MemoryStream();
                content.CopyTo(buffered);
                content.Dispose();
                content = buffered;
            }
            content.Seek(0, SeekOrigin.Begin);
            return ext switch
            {
                ".docx" => ExtractDocx(content),
                ".xlsx" => ExtractXlsx(content),
                ".pptx" => ExtractPptx(content),
                ".pdf" => ExtractPdf(content),
                _ => null,
            };
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentTextExtractor] {ex}", ex);
            
            return null;
        }
    }

    

    private static string? ExtractDocx(Stream content)
    {
        using var archive = OpenZip(content);
        var entry = archive.GetEntry("word/document.xml");
        if (entry is null) return null;
        XDocument document;
        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
        {
            document = XDocument.Load(reader);
        }

        var lines = new List<string>();
        foreach (var paragraph in document.Descendants().Where(e => e.Name.LocalName == "p"))
        {
            var text = string.Concat(paragraph.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
            if (string.IsNullOrWhiteSpace(text))
            {
                if (lines.Count > 0 && lines[^1].Length > 0) lines.Add(string.Empty);
                continue;
            }
            var style = paragraph.Descendants().FirstOrDefault(e => e.Name.LocalName == "pStyle")
                ?.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value;
            lines.Add(HeadingPrefix(style) + text.Trim());
        }
        return Normalize(lines);
    }

        private static string HeadingPrefix(string? style)
    {
        if (string.IsNullOrEmpty(style)) return string.Empty;
        return Regex.Match(style, "^Heading([1-6])$", RegexOptions.IgnoreCase) is { Success: true } level
            ? new string('#', int.Parse(level.Groups[1].Value)) + " "
            : string.Empty;
    }

    

    private static string? ExtractXlsx(Stream content)
    {
        using var archive = OpenZip(content);
        var workbook = LoadEntryXml(archive, "xl/workbook.xml");
        if (workbook is null) return null;
        var rels = LoadEntryXml(archive, "xl/_rels/workbook.xml.rels");
        if (rels is null) return null;

        
        var relTargets = rels.Descendants().Where(e => e.Name.LocalName == "Relationship")
            .Select(e => (Id: Attr(e, "Id"), Target: Attr(e, "Target")))
            .Where(r => r.Id is not null && r.Target is not null)
            .ToDictionary(r => r.Id!, r => r.Target!.TrimStart('/'));

        var sharedStrings = LoadSharedStrings(archive);

        var lines = new List<string>();
        foreach (var sheet in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            var name = Attr(sheet, "name");
            var relId = Attr(sheet, "id") ?? Attr(sheet, "relationship");
            if (name is null || relId is null || !relTargets.TryGetValue(relId, out var target)) continue;
            var sheetXml = LoadEntryXml(archive, "xl/" + target);
            if (sheetXml is null) continue;

            lines.Add("# " + name);
            foreach (var row in sheetXml.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                var cells = new List<string>();
                var lastColumn = 0;
                foreach (var cell in row.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    
                    var column = ColumnIndex(Attr(cell, "r"));
                    while (lastColumn < column - 1)
                    {
                        cells.Add(string.Empty);
                        lastColumn++;
                    }
                    lastColumn = Math.Max(lastColumn, column);
                    var value = CellValue(cell, sharedStrings);
                    if (value.Length > 0) cells.Add(value);
                }
                var rowText = string.Join("\t", cells).TrimEnd('\t');
                if (rowText.Length > 0) lines.Add(rowText);
            }
            lines.Add(string.Empty);
        }
        return lines.Count > 0 ? Normalize(lines) : null;
    }

        private static string CellValue(XElement cell, IReadOnlyList<string> sharedStrings)
    {
        var type = Attr(cell, "t");
        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
        }
        var value = cell.Descendants().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return type == "s" && int.TryParse(value, out var index) && index >= 0 && index < sharedStrings.Count
            ? sharedStrings[index]
            : value;
    }

    private static IReadOnlyList<string> LoadSharedStrings(ZipArchive archive)
    {
        var xml = LoadEntryXml(archive, "xl/sharedStrings.xml");
        if (xml is null) return [];
        return [.. xml.Descendants().Where(e => e.Name.LocalName == "si")
            .Select(si => string.Concat(si.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value)))];
    }

        private static int ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return 0;
        var column = 0;
        foreach (var ch in reference)
        {
            if (!char.IsAsciiLetter(ch)) break;
            column = column * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return column;
    }

    

    private static string? ExtractPptx(Stream content)
    {
        using var archive = OpenZip(content);
        var slides = archive.Entries
            .Select(e => (Entry: e, Number: SlideNumber(e.FullName)))
            .Where(s => s.Number > 0)
            .OrderBy(s => s.Number)
            .ToList();
        if (slides.Count == 0) return null;

        var lines = new List<string>();
        foreach (var (entry, number) in slides)
        {
            XDocument document;
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
            {
                document = XDocument.Load(reader);
            }
            lines.Add("## Slide " + number);
            foreach (var paragraph in document.Descendants().Where(e => e.Name.LocalName == "p"))
            {
                var text = string.Concat(paragraph.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value)).Trim();
                if (text.Length > 0) lines.Add(text);
            }
            lines.Add(string.Empty);
        }
        return Normalize(lines);
    }

        private static int SlideNumber(string entryName) =>
        Regex.Match(entryName.Replace('\\', '/'), "(^|/)ppt/slides/slide([0-9]+)\\.xml$") is { Success: true } match
            && int.TryParse(match.Groups[2].Value, out var number) ? number : 0;

    

    private static string? ExtractPdf(Stream content)
    {
        var lines = new List<string>();
        using var document = UglyToad.PdfPig.PdfDocument.Open(content);
        foreach (var page in document.GetPages())
        {
            var text = page.Text;
            if (string.IsNullOrWhiteSpace(text)) continue;
            lines.Add(text.Replace("\r\n", "\n").Trim());
            lines.Add(string.Empty);
        }
        return lines.Count > 0 ? Normalize(lines) : string.Empty;
    }

    

    private static ZipArchive OpenZip(Stream content) => new(content, ZipArchiveMode.Read, leaveOpen: true);

    private static XDocument? LoadEntryXml(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName);
        if (entry is null) return null;
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return XDocument.Load(reader);
    }

    private static string? Attr(XElement element, string localName) =>
        element.Attributes().FirstOrDefault(a => a.Name.LocalName == localName)?.Value;

        private static string Normalize(List<string> lines)
    {
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines) + "\n";
    }
}
