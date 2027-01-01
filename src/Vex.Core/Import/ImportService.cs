using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Vex.Core.Paste;

namespace Vex.Core.Import;

public sealed record ImportImage(int Index, string FileName, byte[] Bytes);

public sealed record ImportPreview(
    string SourcePath, string Kind, string Markdown,
    IReadOnlyList<ImportImage> Images, int LostImages, int LostColors);

public static class ImportService
{
    private static readonly Regex CharsetPattern = new("charset\\s*=\\s*[\"']?([\\w-]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsImportCandidate(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension is ".html" or ".htm" or ".docx";
    }

    public static ImportPreview Analyze(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is ".html" or ".htm")
        {
            var html = ReadHtml(path);
            var result = new HtmlPasteConverter().Analyze(html);
            return new ImportPreview(path, "html", result.Markdown, [], result.LostImages, result.LostColors);
        }
        if (extension is ".docx")
        {
            var result = DocxToMarkdown.Convert(File.ReadAllBytes(path));
            var images = result.Images
                .Select(image => new ImportImage(image.Index, image.FileName, image.Bytes))
                .ToList();
            return new ImportPreview(path, "docx", result.Markdown, images, result.SkippedImages, 0);
        }
        throw new NotSupportedException("Unsupported import source: " + extension);
    }

    private static string ReadHtml(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes[3..]);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes[2..]);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes[2..]);
        }
        var declared = DetectDeclaredCharset(bytes);
        if (declared is not null)
        {
            var normalized = declared.ToLowerInvariant() switch
            {
                "gb2312" or "gbk" or "gb18030" => "GB18030",
                var name => name,
            };
            try
            {
                return Encoding.GetEncoding(normalized).GetString(bytes);
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Import] charset {declared}: {error.Message}", error);
            }
        }
        return Encoding.UTF8.GetString(bytes);
    }

    private static string? DetectDeclaredCharset(byte[] bytes)
    {
        var probe = bytes.Length > 2048 ? bytes[..2048] : bytes;
        var match = CharsetPattern.Match(Encoding.Latin1.GetString(probe));
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string MergeImages(string markdown, IReadOnlyDictionary<int, string> imagePaths)
    {
        var builder = new StringBuilder(markdown.Length);
        var index = 0;
        while (index < markdown.Length)
        {
            var start = markdown.IndexOf("{{vex-import-image:", index, StringComparison.Ordinal);
            if (start < 0)
            {
                builder.Append(markdown[index..]);
                break;
            }
            var end = markdown.IndexOf("}}", start + 19, StringComparison.Ordinal);
            if (end < 0)
            {
                builder.Append(markdown[index..]);
                break;
            }
            var token = markdown[start..(end + 2)];
            builder.Append(markdown[index..start]);
            if (int.TryParse(token["{{vex-import-image:".Length..^2], out var imageIndex)
                && imagePaths.TryGetValue(imageIndex, out var path))
            {
                builder.Append("![](").Append(path).Append(')');
            }
            index = end + 2;
        }
        return builder.ToString();
    }
}
