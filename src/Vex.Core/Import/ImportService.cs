using System.Text;
using Vex.Core.Paste;

namespace Vex.Core.Import;

public sealed record ImportImage(int Index, string FileName, byte[] Bytes);

public sealed record ImportPreview(
    string SourcePath, string Kind, string Markdown,
    IReadOnlyList<ImportImage> Images, int LostImages, int LostColors);

public static class ImportService
{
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
            var html = File.ReadAllText(path);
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
