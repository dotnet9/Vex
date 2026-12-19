using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Vex.Core.Import;

public static partial class DocumentImportConverter
{
    public static string FromPdf(Stream content)
    {
        if (!content.CanSeek)
        {
            var buffered = new MemoryStream();
            content.CopyTo(buffered);
            content.Dispose();
            content = buffered;
        }
        content.Seek(0, SeekOrigin.Begin);
        var lines = new List<string>();
        using var document = UglyToad.PdfPig.PdfDocument.Open(content);
        foreach (var page in document.GetPages())
        {
            var text = page.Text;
            if (string.IsNullOrWhiteSpace(text)) continue;
            lines.Add(text.Replace("\r\n", "\n").Trim());
            lines.Add(string.Empty);
        }
        return Normalize(lines);
    }

    public static string FromWord(Stream content)
    {
        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        var document = archive.GetEntry("word/document.xml");
        if (document is null)
        {
            throw new InvalidDataException("The document package does not contain word/document.xml.");
        }
        using var stream = document.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var xml = reader.ReadToEnd();
        var lines = new List<string>();
        foreach (Match paragraph in ParagraphXml().Matches(xml))
        {
            var style = StyleXml().Match(paragraph.Value) is { Success: true } match
                ? match.Groups[1].Value
                : string.Empty;
            var text = string.Concat(TextXml().Matches(paragraph.Value).Select(m => m.Groups[1].Value));
            if (string.IsNullOrWhiteSpace(text))
            {
                if (lines.Count > 0 && lines[^1].Length > 0) lines.Add(string.Empty);
                continue;
            }
            lines.Add(HeadingPrefix(style) + text.Trim());
        }
        return Normalize(lines);
    }

    private static string HeadingPrefix(string style) => style.ToLowerInvariant() switch
    {
        "heading1" or "1" or "t1" => "# ",
        "heading2" or "2" or "t2" => "## ",
        "heading3" or "3" or "t3" => "### ",
        "heading4" or "4" or "t4" => "#### ",
        "heading5" or "5" or "t5" => "##### ",
        "heading6" or "6" or "t6" => "###### ",
        "title" => "# ",
        _ => string.Empty,
    };

    private static string Normalize(List<string> lines)
    {
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines) + "\n";
    }

    [GeneratedRegex("<w:p [^>]*>.*?</w:p>|<w:p>.*?</w:p>", RegexOptions.Singleline)]
    private static partial Regex ParagraphXml();

    [GeneratedRegex("<w:pStyle w:val=\"([^\"]+)\"")]
    private static partial Regex StyleXml();

    [GeneratedRegex("<w:t[^>]*>(.*?)</w:t>", RegexOptions.Singleline)]
    private static partial Regex TextXml();
}
