using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Markdig;
using Vex.Core.FrontMatter;

namespace Vex.Core.Export;

public static class ExportService
{
    private static readonly MarkdownPipeline ExportPipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UseAdvancedExtensions()
        .Build();

    public static async Task ExportMarkdownAsync(string markdown, string outputPath)
    {
        await WriteAtomicallyAsync(outputPath, markdown);
    }

    public static async Task ExportHtmlAsync(string markdown, string outputPath)
    {
        var result = FrontMatterService.Parse(markdown);
        var body = Markdig.Markdown.ToHtml(result.Body, ExportPipeline);
        var document = BuildHtmlDocument(result, body);
        await WriteAtomicallyAsync(outputPath, document);
    }

    private static string BuildHtmlDocument(FrontMatterResult frontMatter, string body)
    {
        var builder = new StringBuilder();
        builder.Append("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n<meta charset=\"utf-8\">\n");
        var title = "维刻 Vex";
        foreach (var entry in frontMatter.Entries)
        {
            if (entry.Key.Equals("title", StringComparison.OrdinalIgnoreCase))
            {
                title = entry.Value;
            }
        }
        builder.Append("<title>").Append(Escape(title)).Append("</title>\n");
        builder.Append("<style>body{max-width:820px;margin:40px auto;padding:0 24px;font-family:sans-serif;line-height:1.7;color:#1f2328}pre{background:#f3f3f3;padding:12px;border-radius:8px;overflow:auto}code{font-family:monospace}table{border-collapse:collapse}td,th{border:1px solid #ddd;padding:6px 10px}blockquote{border-left:3px solid #ccc;margin:0;padding-left:14px;color:#555}</style>\n");
        builder.Append("</head>\n<body>\n");
        if (frontMatter.HasFrontMatter && frontMatter.Entries.Count > 0)
        {
            builder.Append("<div class=\"front-matter\">\n");
            foreach (var entry in frontMatter.Entries)
            {
                builder.Append("<div><span class=\"fm-key\">").Append(Escape(entry.Key)).Append("</span> <span class=\"fm-value\">").Append(Escape(entry.Value)).Append("</span></div>\n");
            }
            builder.Append("</div>\n");
        }
        builder.Append(body);
        builder.Append("\n</body>\n</html>\n");
        return builder.ToString();
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }

    private static async Task WriteAtomicallyAsync(string path, string content)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
