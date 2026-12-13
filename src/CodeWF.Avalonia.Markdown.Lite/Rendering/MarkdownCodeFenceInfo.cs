using Markdig.Syntax;

namespace CodeWF.Avalonia.Markdown.Rendering;

internal sealed record MarkdownCodeFenceInfo(string? Language, string? Path, int? StartLine, int? EndLine)
{
        public static MarkdownCodeFenceInfo From(CodeBlock codeBlock)
    {
        if (codeBlock is not FencedCodeBlock fenced)
        {
            return new MarkdownCodeFenceInfo(null, null, null, null);
        }

        var info = string.IsNullOrWhiteSpace(fenced.Arguments)
            ? fenced.Info
            : string.IsNullOrWhiteSpace(fenced.Info)
                ? fenced.Arguments
                : $"{fenced.Info} {fenced.Arguments}";
        return Parse(info);
    }

    public static MarkdownCodeFenceInfo Parse(string? info)
    {
        if (string.IsNullOrWhiteSpace(info))
        {
            return new MarkdownCodeFenceInfo(null, null, null, null);
        }

        var parts = info.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var language = parts.Length > 0 ? parts[0] : null;
        string? path = null;
        int? start = null, end = null;
        for (var i = 1; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Contains('=') || part.StartsWith('{'))
            {
                continue;
            }

            var hash = part.IndexOf("#L", StringComparison.Ordinal);
            if (hash >= 0)
            {
                var range = part[(hash + 2)..].Split('-', 'L');
                if (int.TryParse(range[0], out var lineStart))
                {
                    start = lineStart;
                    end = range.Length > 1 && int.TryParse(range[^1], out var lineEnd) ? lineEnd : lineStart;
                }

                part = part[..hash];
            }

            if ((part.Contains('/') || part.Contains('.')) && path is null)
            {
                path = part;
            }
        }

        return new MarkdownCodeFenceInfo(language, path, start, end);
    }

        public string ToTitle(string? fallbackLanguage = null)
    {
        var title = string.IsNullOrWhiteSpace(Language) ? fallbackLanguage ?? "text" : Language;
        if (Path is { } path)
        {
            title += " · " + path;
            if (StartLine is { } startLine)
            {
                title += $"#L{startLine}";
                if (EndLine is { } endLine && endLine != startLine)
                {
                    title += $"-{endLine}";
                }
            }
        }

        return title;
    }
}
